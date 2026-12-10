using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// MediaPipe FaceLandmarker 결과(ARKit 이름 표정 점수 0~1, 얼굴 회전) → iFacialMocap 패킷 문자열.
// iPhone과 같은 문자열을 만들어 기존 필터·녹화·네트워크·표정 매핑을 그대로 쓴다. 엔진 의존 없이 계산만 한다.
//
// 좌우·부호 기준은 iFacialMocap 실측(2026-12-11 A3 녹화)에 맞춘다.
//   머리: x 아래 +, y 본인 오른쪽 +, z 본인 왼쪽으로 기울임 +. 눈: 머리와 같은 부호.
//   이름: iFacialMocap은 좌우 표정을 거울 기준으로 보낸다(본인 오른쪽 = _L, 씬의 swapLeftRightEye가 되돌린다).
//   MediaPipe의 Left/Right는 촬영된 사람 본인 기준이므로(공식 Face Landmarker 문서, 좌우 반전 입력이면 뒤집힘) Left → _R로 옮긴다.
//   눈 회전은 본인 왼쪽 눈 → leftEye#, 오른쪽 눈 → rightEye#로 보낸다(애니메이터가 같은 이름의 눈 뼈에 적용).
public static class WebcamFacePacket
{
    public const float EyeLookDegrees = 25f; // eyeLook 점수 1일 때 눈 회전 각도
    private const string LeftSuffix = "_L";
    private const string RightSuffix = "_R";
    private const string NeutralName = "_neutral";

    // eyeBlinkLeft(본인 왼쪽) → eyeBlink_R(iFacialMocap 거울 기준), jawOpen → jawOpen, _neutral → null(보내지 않음)
    public static string ToFacialMocapName(string arKitName)
    {
        if (string.IsNullOrEmpty(arKitName) || arKitName == NeutralName) return null;
        if (!FacialMocapArKitNames.IsSided(arKitName, out string baseName, out bool isLeft)) return arKitName;
        return baseName + (isLeft ? RightSuffix : LeftSuffix);
    }

    // 얼굴 회전(카메라 좌표: x 화면 오른쪽, y 위, z 카메라 쪽, 정면일 때 단위 회전) → iFacialMocap 머리 각도(도)
    public static Vector3 HeadEuler(Vector3 faceForward, Vector3 faceUp)
    {
        float pitchDown = Mathf.Asin(Mathf.Clamp(-faceForward.y, -1f, 1f)) * Mathf.Rad2Deg;
        float yawToOwnRight = -Mathf.Atan2(faceForward.x, faceForward.z) * Mathf.Rad2Deg; // 본인 오른쪽 = 화면 왼쪽
        float rollToOwnLeft = Mathf.Atan2(faceUp.x, faceUp.y) * Mathf.Rad2Deg;           // 본인 왼쪽 = 화면 오른쪽
        return new Vector3(pitchDown, yawToOwnRight, rollToOwnLeft);
    }

    // MediaPipe Unity 플러그인의 얼굴 변환 행렬 → iFacialMocap 머리 각도.
    // 플러그인은 MediaPipe 좌표(x 화면 오른쪽, y 위, z 카메라 쪽)를 z 반전해 넘기므로 되돌려서 읽는다.
    public static Vector3 HeadEulerFromPluginMatrix(Matrix4x4 pluginMatrix)
    {
        Vector4 zColumn = pluginMatrix.GetColumn(2);
        Vector4 yColumn = pluginMatrix.GetColumn(1);
        var faceForward = new Vector3(-zColumn.x, -zColumn.y, zColumn.z);
        var faceUp = new Vector3(yColumn.x, yColumn.y, -yColumn.z);
        return HeadEuler(faceForward.normalized, faceUp.normalized);
    }

    // 한쪽 눈의 eyeLook 점수 → 눈 회전(도). 시선이 본인 오른쪽으로 가면 y +, 아래로 가면 x +.
    // isOwnRightEye: 본인 오른쪽 눈이면 바깥쪽(Out)이 본인 오른쪽이다.
    public static Vector3 EyeEuler(float lookUp, float lookDown, float lookIn, float lookOut, bool isOwnRightEye)
    {
        float toOwnRight = isOwnRightEye ? lookOut - lookIn : lookIn - lookOut;
        return new Vector3((lookDown - lookUp) * EyeLookDegrees, toOwnRight * EyeLookDegrees, 0f);
    }

    // scores: ARKit 이름 → 0~1. 결과 예: "eyeBlink_L-12|...|=head#x,y,z,0,0,0|rightEye#x,y,z|leftEye#x,y,z|"
    // 표정은 ARKit 52개를 항상 같은 순서로 보낸다. MediaPipe에 없는 값(tongueOut)과 _neutral 같은 다른 이름은 0·제외로 정리된다.
    public static string Build(IReadOnlyDictionary<string, float> scores, Vector3 headEuler, StringBuilder buffer)
    {
        buffer.Clear();
        foreach (string arKitName in FacialMocapArKitNames.Ordered)
        {
            int weight = Mathf.RoundToInt(Score(scores, arKitName) * FacialMocapBlendShapeParser.MaxWeight);
            buffer.Append(ToFacialMocapName(arKitName)).Append('-').Append(weight.ToString(CultureInfo.InvariantCulture)).Append('|');
        }

        Vector3 ownLeftEye = EyeEuler(Score(scores, "eyeLookUpLeft"), Score(scores, "eyeLookDownLeft"),
            Score(scores, "eyeLookInLeft"), Score(scores, "eyeLookOutLeft"), isOwnRightEye: false);
        Vector3 ownRightEye = EyeEuler(Score(scores, "eyeLookUpRight"), Score(scores, "eyeLookDownRight"),
            Score(scores, "eyeLookInRight"), Score(scores, "eyeLookOutRight"), isOwnRightEye: true);

        buffer.Append("=head#");
        AppendVector(buffer, headEuler);
        buffer.Append(",0,0,0|rightEye#");
        AppendVector(buffer, ownRightEye);
        buffer.Append("|leftEye#");
        AppendVector(buffer, ownLeftEye);
        buffer.Append('|');
        return buffer.ToString();
    }

    private static float Score(IReadOnlyDictionary<string, float> scores, string name)
    {
        return scores.TryGetValue(name, out float value) ? Mathf.Clamp01(value) : 0f;
    }

    private static void AppendVector(StringBuilder buffer, Vector3 value)
    {
        buffer.Append(value.x.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
            .Append(value.y.ToString("F3", CultureInfo.InvariantCulture)).Append(',')
            .Append(value.z.ToString("F3", CultureInfo.InvariantCulture));
    }
}
