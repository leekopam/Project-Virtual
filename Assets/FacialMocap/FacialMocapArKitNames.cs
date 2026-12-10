using System.Collections.Generic;

// ARKit 52개 표정 이름의 고정 순서 표(Apple ARFaceAnchor.BlendShapeLocation 문서의 분류 순서).
// 네트워크 전송 순서와 이름 변환이 모두 이 표 하나를 쓴다.
public static class FacialMocapArKitNames
{
    public const string LeftSuffix = "Left";
    public const string RightSuffix = "Right";

    public static readonly IReadOnlyList<string> Ordered = new[]
    {
        // 왼눈
        "eyeBlinkLeft", "eyeLookDownLeft", "eyeLookInLeft", "eyeLookOutLeft", "eyeLookUpLeft", "eyeSquintLeft", "eyeWideLeft",
        // 오른눈
        "eyeBlinkRight", "eyeLookDownRight", "eyeLookInRight", "eyeLookOutRight", "eyeLookUpRight", "eyeSquintRight", "eyeWideRight",
        // 입·턱
        "jawForward", "jawLeft", "jawRight", "jawOpen",
        "mouthClose", "mouthFunnel", "mouthPucker", "mouthLeft", "mouthRight",
        "mouthSmileLeft", "mouthSmileRight", "mouthFrownLeft", "mouthFrownRight",
        "mouthDimpleLeft", "mouthDimpleRight", "mouthStretchLeft", "mouthStretchRight",
        "mouthRollLower", "mouthRollUpper", "mouthShrugLower", "mouthShrugUpper",
        "mouthPressLeft", "mouthPressRight", "mouthLowerDownLeft", "mouthLowerDownRight",
        "mouthUpperUpLeft", "mouthUpperUpRight",
        // 눈썹
        "browDownLeft", "browDownRight", "browInnerUp", "browOuterUpLeft", "browOuterUpRight",
        // 볼·코·혀
        "cheekPuff", "cheekSquintLeft", "cheekSquintRight",
        "noseSneerLeft", "noseSneerRight",
        "tongueOut",
    };

    // 좌우가 나뉜 이름인지. jawLeft·mouthLeft처럼 방향 자체를 뜻하는 이름은 쌍이 아니므로 제외한다.
    public static bool IsSided(string arKitName, out string baseName, out bool isLeft)
    {
        isLeft = arKitName.EndsWith(LeftSuffix, System.StringComparison.Ordinal);
        bool isRight = arKitName.EndsWith(RightSuffix, System.StringComparison.Ordinal);
        int suffixLength = isLeft ? LeftSuffix.Length : RightSuffix.Length;
        baseName = isLeft || isRight ? arKitName.Substring(0, arKitName.Length - suffixLength) : arKitName;

        bool isDirectionName = baseName == "jaw" || baseName == "mouth";
        return (isLeft || isRight) && !isDirectionName;
    }
}
