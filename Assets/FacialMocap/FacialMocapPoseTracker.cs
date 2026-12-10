using System;
using System.Collections.Generic;
using UnityEngine;

// iFacialMocap 패킷을 해석해 최신 표정·머리·눈 자세를 유지한다.
public sealed class FacialMocapPoseTracker
{
    private const string HeadMarker = "head#";
    private const string RightEyeMarker = "rightEye#";
    private const string LeftEyeMarker = "leftEye#";

    private readonly Dictionary<string, float> blendShapes = new Dictionary<string, float>();

    public IReadOnlyDictionary<string, float> BlendShapes => blendShapes;
    public Vector3 HeadEuler { get; private set; }
    public Vector3 LeftEyeEuler { get; private set; }
    public Vector3 RightEyeEuler { get; private set; }

    public void ProcessPacket(string data, bool swapLeftRightEye)
    {
        foreach (string valuePair in data.Split('|'))
        {
            if (string.IsNullOrEmpty(valuePair)) continue;

            int headIndex = valuePair.IndexOf(HeadMarker, StringComparison.Ordinal);
            if (headIndex >= 0)
            {
                TryStoreHeadRotation(valuePair.Substring(headIndex + HeadMarker.Length));
            }
            else if (valuePair.Contains(RightEyeMarker))
            {
                TryStoreEyeRotation(valuePair, RightEyeMarker, false);
            }
            else if (valuePair.Contains(LeftEyeMarker))
            {
                TryStoreEyeRotation(valuePair, LeftEyeMarker, true);
            }
            else if (FacialMocapBlendShapeParser.TryParse(valuePair, out string name, out float weight))
            {
                blendShapes[FacialMocapExpressionRemapper.Remap(name, swapLeftRightEye)] = weight;
            }
        }
    }

    // head#은 회전 X,Y,Z(도) 다음에 위치 X,Y,Z가 온다. 앞의 회전 3개만 사용한다.
    private void TryStoreHeadRotation(string rawData)
    {
        if (!FacialMocapRotationParser.TryParseEuler(rawData, out Vector3 rotation)) return;

        HeadEuler = new Vector3(
            NormalizeAngle(rotation.x),
            NormalizeAngle(rotation.y),
            NormalizeAngle(rotation.z));
    }

    private void TryStoreEyeRotation(string valuePair, string marker, bool isLeftEye)
    {
        int markerIndex = valuePair.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0) return;

        string rawData = valuePair.Substring(markerIndex + marker.Length);
        if (!FacialMocapRotationParser.TryParseEuler(rawData, out Vector3 rotation)) return;

        if (isLeftEye)
            LeftEyeEuler = rotation;
        else
            RightEyeEuler = rotation;
    }

    // 각도를 -180 ~ 180 사이로 정규화한다.
    public static float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }
}
