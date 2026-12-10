using System;
using System.Collections.Generic;
using UnityEngine;

// 머리·좌우 눈 목표 각도(도). 각 뼈의 초기 자세 기준 상대 회전이다.
public readonly struct FacialMocapRigAngles
{
    public FacialMocapRigAngles(Vector3 head, Vector3 leftEye, Vector3 rightEye)
    {
        Head = head;
        LeftEye = leftEye;
        RightEye = rightEye;
    }

    public Vector3 Head { get; }
    public Vector3 LeftEye { get; }
    public Vector3 RightEye { get; }
}

// 목표 표정·각도를 One Euro 필터로 다듬어 얼굴 메시와 머리·눈 뼈에 쓴다.
public sealed class FacialMocapRigApplier
{
    private readonly SkinnedMeshRenderer faceMesh;
    private readonly Transform headBone;
    private readonly Transform leftEyeBone;
    private readonly Transform rightEyeBone;
    private readonly Quaternion headNeutral;
    private readonly Quaternion leftEyeNeutral;
    private readonly Quaternion rightEyeNeutral;
    private readonly Dictionary<string, int> blendShapeIndices;
    private readonly Dictionary<string, FacialMocapOneEuroFilter> weightFilters =
        new Dictionary<string, FacialMocapOneEuroFilter>();
    private readonly FacialMocapOneEuroFilter[] headFilters = CreateAxisFilters();
    private readonly FacialMocapOneEuroFilter[] leftEyeFilters = CreateAxisFilters();
    private readonly FacialMocapOneEuroFilter[] rightEyeFilters = CreateAxisFilters();

    public FacialMocapRigApplier(
        SkinnedMeshRenderer faceMesh,
        Transform headBone,
        Transform leftEyeBone,
        Transform rightEyeBone)
    {
        this.faceMesh = faceMesh;
        this.headBone = headBone;
        this.leftEyeBone = leftEyeBone;
        this.rightEyeBone = rightEyeBone;
        headNeutral = headBone != null ? headBone.localRotation : Quaternion.identity;
        leftEyeNeutral = leftEyeBone != null ? leftEyeBone.localRotation : Quaternion.identity;
        rightEyeNeutral = rightEyeBone != null ? rightEyeBone.localRotation : Quaternion.identity;
        blendShapeIndices = BuildBlendShapeIndices(faceMesh);
    }

    public void Apply(
        IReadOnlyDictionary<string, float> weightTargets,
        FacialMocapRigAngles angleTargets,
        float deltaTime,
        FacialMocapSmoothingSettings smoothing)
    {
        ApplyWeights(weightTargets, deltaTime, smoothing);
        ApplyBone(headBone, headNeutral, headFilters, angleTargets.Head, deltaTime, smoothing);
        ApplyBone(leftEyeBone, leftEyeNeutral, leftEyeFilters, angleTargets.LeftEye, deltaTime, smoothing);
        ApplyBone(rightEyeBone, rightEyeNeutral, rightEyeFilters, angleTargets.RightEye, deltaTime, smoothing);
    }

    // 필터를 거친 최신 값을 전송 프레임 순서로 복사한다. avatarNames[i]는 ARKit 고정 순서 i번째 표정의 아바타 이름이다.
    public FacialMocapRigAngles CopyFilteredFrame(IReadOnlyList<string> avatarNames, float[] weights)
    {
        if (avatarNames == null) throw new ArgumentNullException(nameof(avatarNames));
        if (weights == null) throw new ArgumentNullException(nameof(weights));
        if (weights.Length != avatarNames.Count)
            throw new ArgumentException("가중치 배열 길이가 표정 이름 수와 다릅니다.", nameof(weights));

        for (int index = 0; index < avatarNames.Count; index++)
        {
            bool hasFilter = weightFilters.TryGetValue(avatarNames[index], out FacialMocapOneEuroFilter filter);
            weights[index] = hasFilter ? Mathf.Clamp(filter.LastValue, 0f, FacialMocapBlendShapeParser.MaxWeight) : 0f;
        }

        return new FacialMocapRigAngles(LastAngles(headFilters), LastAngles(leftEyeFilters), LastAngles(rightEyeFilters));
    }

    // 메시에 실제로 적용된 표정 가중치를 0~1로 복사한다(VMC 송신용).
    public void CopyAppliedWeights(List<KeyValuePair<string, float>> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));

        destination.Clear();
        if (faceMesh == null) return;

        foreach (string name in weightFilters.Keys)
        {
            if (!blendShapeIndices.TryGetValue(name, out int index)) continue;
            destination.Add(new KeyValuePair<string, float>(
                name,
                Mathf.Clamp01(faceMesh.GetBlendShapeWeight(index) / FacialMocapBlendShapeParser.MaxWeight)));
        }
    }

    private void ApplyWeights(
        IReadOnlyDictionary<string, float> weightTargets,
        float deltaTime,
        FacialMocapSmoothingSettings smoothing)
    {
        if (faceMesh == null) return;

        foreach (KeyValuePair<string, float> target in weightTargets)
        {
            if (!blendShapeIndices.TryGetValue(target.Key, out int index)) continue;

            if (!weightFilters.TryGetValue(target.Key, out FacialMocapOneEuroFilter filter))
            {
                filter = new FacialMocapOneEuroFilter();
                // 첫 값이 메시의 현재 가중치에서 출발하도록 초기화한다.
                filter.Reset(faceMesh.GetBlendShapeWeight(index));
                weightFilters.Add(target.Key, filter);
            }

            float weight = Step(filter, target.Value, deltaTime, smoothing);
            faceMesh.SetBlendShapeWeight(index, Mathf.Clamp(weight, 0f, FacialMocapBlendShapeParser.MaxWeight));
        }
    }

    private static void ApplyBone(
        Transform bone,
        Quaternion neutral,
        FacialMocapOneEuroFilter[] axisFilters,
        Vector3 targetEuler,
        float deltaTime,
        FacialMocapSmoothingSettings smoothing)
    {
        if (bone == null) return;

        var filtered = new Vector3(
            FilterAngle(axisFilters[0], targetEuler.x, deltaTime, smoothing),
            FilterAngle(axisFilters[1], targetEuler.y, deltaTime, smoothing),
            FilterAngle(axisFilters[2], targetEuler.z, deltaTime, smoothing));
        bone.localRotation = neutral * Quaternion.Euler(filtered);
    }

    // ±180도 경계를 넘을 때 360도 돌아가지 않도록 직전 값에서 가까운 쪽 각도로 바꿔 거른다.
    private static float FilterAngle(
        FacialMocapOneEuroFilter filter,
        float targetDegrees,
        float deltaTime,
        FacialMocapSmoothingSettings smoothing)
    {
        float nearestTarget = filter.LastValue + Mathf.DeltaAngle(filter.LastValue, targetDegrees);
        return Step(filter, nearestTarget, deltaTime, smoothing);
    }

    // 필터를 끈 경우에도 마지막 값은 갱신해 네트워크 프레임 복사(CopyFilteredFrame)가 같은 값을 쓰게 한다.
    private static float Step(
        FacialMocapOneEuroFilter filter,
        float target,
        float deltaTime,
        FacialMocapSmoothingSettings smoothing)
    {
        if (smoothing.enableFilter)
            return filter.Filter(target, deltaTime, smoothing.minCutoffHz, smoothing.beta);

        filter.Reset(target);
        return target;
    }

    private static Vector3 LastAngles(FacialMocapOneEuroFilter[] axisFilters)
    {
        return new Vector3(axisFilters[0].LastValue, axisFilters[1].LastValue, axisFilters[2].LastValue);
    }

    // 뼈는 초기 자세(상대 각도 0)에서 출발해 첫 패킷에서 튀지 않게 한다.
    private static FacialMocapOneEuroFilter[] CreateAxisFilters()
    {
        var filters = new FacialMocapOneEuroFilter[3];
        for (int axis = 0; axis < filters.Length; axis++)
        {
            filters[axis] = new FacialMocapOneEuroFilter();
            filters[axis].Reset(0f);
        }

        return filters;
    }

    // "00.이름" 형태의 접두를 벗긴 이름으로도 찾을 수 있게 색인한다.
    private static Dictionary<string, int> BuildBlendShapeIndices(SkinnedMeshRenderer faceMesh)
    {
        // Perfect Sync 모델마다 대소문자 표기가 달라(eyeBlinkLeft, EyeBlinkLeft) 대소문자를 구분하지 않는다.
        var indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (faceMesh == null || faceMesh.sharedMesh == null) return indices;

        Mesh mesh = faceMesh.sharedMesh;
        for (int index = 0; index < mesh.blendShapeCount; index++)
        {
            AddFirst(indices, mesh.GetBlendShapeName(index), index);
        }

        for (int index = 0; index < mesh.blendShapeCount; index++)
        {
            string fullName = mesh.GetBlendShapeName(index);
            int separatorIndex = fullName.IndexOf('.');
            bool hasNumberPrefix = separatorIndex > 0 &&
                                   int.TryParse(fullName.Substring(0, separatorIndex), out _);
            if (!hasNumberPrefix) continue;

            string normalizedName = fullName.Substring(separatorIndex + 1);
            AddFirst(indices, normalizedName, index);

            if (normalizedName.Length > 1 && normalizedName[0] == 'x')
                AddFirst(indices, normalizedName.Substring(1), index);
        }

        return indices;
    }

    private static void AddFirst(Dictionary<string, int> indices, string name, int index)
    {
        if (!indices.ContainsKey(name))
            indices.Add(name, index);
    }
}
