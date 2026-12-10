using System;
using System.Collections.Generic;
using UnityEngine;

// iFacialMocap 패킷을 해석해 최신 표정·머리·눈 자세를 유지한다.
public sealed class FacialMocapPoseTracker
{
    private const string HeadMarker = "head#";
    private const string RightEyeMarker = "rightEye#";
    private const string LeftEyeMarker = "leftEye#";

    private const char EntrySeparator = '|';

    private readonly Dictionary<string, float> blendShapes = new Dictionary<string, float>();
    private readonly List<string> entryNames = new List<string>();

    public IReadOnlyDictionary<string, float> BlendShapes => blendShapes;
    public Vector3 HeadEuler { get; private set; }
    public Vector3 LeftEyeEuler { get; private set; }
    public Vector3 RightEyeEuler { get; private set; }

    public void ProcessPacket(
        string data,
        bool swapLeftRightEye,
        FacialMocapExpressionNaming naming = FacialMocapExpressionNaming.MmdPreset)
    {
        if (string.IsNullOrEmpty(data)) return;

        // 패킷마다 문자열을 나누지 않고 '|' 사이 구간을 차례로 읽는다.
        int entryIndex = 0;
        for (int start = 0; start < data.Length; entryIndex++)
        {
            int end = data.IndexOf(EntrySeparator, start);
            if (end < 0) end = data.Length;

            ProcessEntry(data.AsSpan(start, end - start), entryIndex, swapLeftRightEye, naming);
            start = end + 1;
        }
    }

    private void ProcessEntry(
        ReadOnlySpan<char> entry,
        int entryIndex,
        bool swapLeftRightEye,
        FacialMocapExpressionNaming naming)
    {
        if (entry.IsEmpty) return;

        int headIndex = entry.IndexOf(HeadMarker.AsSpan());
        if (headIndex >= 0)
        {
            TryStoreHeadRotation(entry.Slice(headIndex + HeadMarker.Length));
        }
        else if (entry.IndexOf(RightEyeMarker.AsSpan()) >= 0)
        {
            TryStoreEyeRotation(entry, RightEyeMarker, false);
        }
        else if (entry.IndexOf(LeftEyeMarker.AsSpan()) >= 0)
        {
            TryStoreEyeRotation(entry, LeftEyeMarker, true);
        }
        else if (FacialMocapBlendShapeParser.TryParse(entry, out ReadOnlySpan<char> name, out float weight))
        {
            string remapped = FacialMocapExpressionRemapper.Remap(ReuseName(name, entryIndex), swapLeftRightEye, naming);
            blendShapes[remapped] = weight;
        }
    }

    // 송신 앱은 매 패킷 같은 순서로 표정을 보내므로, 같은 자리의 직전 이름과 같으면 그 문자열을 재사용한다.
    private string ReuseName(ReadOnlySpan<char> name, int entryIndex)
    {
        while (entryNames.Count <= entryIndex)
            entryNames.Add(null);

        string previous = entryNames[entryIndex];
        bool isSameAsPrevious = previous != null && name.SequenceEqual(previous.AsSpan());
        if (isSameAsPrevious) return previous;

        string created = name.ToString();
        entryNames[entryIndex] = created;
        return created;
    }

    // head#은 회전 X,Y,Z(도) 다음에 위치 X,Y,Z가 온다. 앞의 회전 3개만 사용한다.
    private void TryStoreHeadRotation(ReadOnlySpan<char> rawData)
    {
        if (!FacialMocapRotationParser.TryParseEuler(rawData, out Vector3 rotation)) return;

        HeadEuler = new Vector3(
            NormalizeAngle(rotation.x),
            NormalizeAngle(rotation.y),
            NormalizeAngle(rotation.z));
    }

    private void TryStoreEyeRotation(ReadOnlySpan<char> entry, string marker, bool isLeftEye)
    {
        int markerIndex = entry.IndexOf(marker.AsSpan());
        if (markerIndex < 0) return;

        ReadOnlySpan<char> rawData = entry.Slice(markerIndex + marker.Length);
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
