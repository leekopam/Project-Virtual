using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(500)]
public class iFacialMocapAnimator : MonoBehaviour
{
    private const float NeutralReturnSpeed = 5f;
    // iFacialMocap 머리 각도는 도 단위로 오므로 기본 감도는 1배다.
    private const float DefaultHeadSensitivity = 1f;
    private static readonly Vector3 DefaultRotationMultiplier = new Vector3(1f, -1f, 1f);

    #region 변수 선언
    [Header("설정 조정")]
    [Tooltip("체크하면 내 왼쪽 눈 감을 때 모델도 왼쪽 눈을 감습니다. (체크 해제 시 거울 모드)")]
    public bool swapLeftRightEye = true;

    [Header("캘리브레이션 (보정)")]
    [Tooltip("이 버튼을 체크하면 현재 머리 각도를 0점으로 설정합니다. (기울어짐 해결)")]
    public bool calibrateNow = false;

    [Tooltip("현재 적용된 보정값 (자동 설정됨)")]
    public Vector3 calibrationOffsetEuler;

    [Tooltip("저장할 캐릭터 보정 프로필 이름 (비어있으면 GameObject 이름 사용)")]
    public string calibrationProfileName = "";

    [Header("회전 보정 (최종 감도 및 오프셋)")]
    [Tooltip("각 축별 회전 방향 및 세기 (X: Pitch, Y: Yaw, Z: Roll). -1은 반전.")]
    public Vector3 rotationMultiplier = DefaultRotationMultiplier;

    [Tooltip("전체 감도 (수신 각도에 곱하는 배율, 1이면 실제 각도 그대로)")]
    public float headSensitivity = DefaultHeadSensitivity;

    [Tooltip("추가 수동 오프셋 (필요시 사용)")]
    public Vector3 additionalOffset = Vector3.zero;

    [Header("눈 회전 보정")]
    [Tooltip("각 축별 눈 회전 방향. iFacialMocap의 눈 각도는 도 단위로 적용됩니다.")]
    public Vector3 eyeRotationMultiplier = new Vector3(1f, -1f, 1f);

    [Tooltip("눈 회전 전체 감도")]
    [Min(0f)]
    public float eyeSensitivity = 1f;

    [Tooltip("비정상 패킷으로 인한 과도한 눈 회전을 막는 축별 제한 각도")]
    public Vector3 eyeRotationLimit = new Vector3(25f, 35f, 15f);

    [Tooltip("패킷 재수신과 일반 추적 시 적용할 보간 속도")]
    [Min(0.1f)]
    public float trackingSmoothingSpeed = 12f;

    [Header("연결 대상")]
    [Tooltip("표정 데이터를 보내는 UDPReceiver. 비어있으면 수신 데이터를 적용하지 않습니다.")]
    public UDPReceiver receiver;
    public SkinnedMeshRenderer faceMeshRenderer;
    public Transform headBone;
    public Transform leftEyeBone;
    public Transform rightEyeBone;

    private readonly FacialMocapPoseTracker poseTracker = new FacialMocapPoseTracker();
    private readonly FacialMocapCalibrationStatus calibration = new FacialMocapCalibrationStatus();
    private readonly Dictionary<string, int> blendShapeIndices = new Dictionary<string, int>();

    private Quaternion initialHeadRotation;
    private Quaternion initialLeftEyeRotation;
    private Quaternion initialRightEyeRotation;
    private bool isConnected;

    public FacialMocapCalibrationStatus Calibration => calibration;
    #endregion

    #region 유니티 라이프사이클
    private void Start()
    {
        if (faceMeshRenderer == null) faceMeshRenderer = FacialMocapBoneResolver.FindFaceMesh(this);
        if (headBone == null) headBone = FacialMocapBoneResolver.FindHeadBone(this);
        if (leftEyeBone == null) leftEyeBone = FacialMocapBoneResolver.FindEyeBone(this, true);
        if (rightEyeBone == null) rightEyeBone = FacialMocapBoneResolver.FindEyeBone(this, false);
        CacheBlendShapeIndices();

        // 보정 기준으로 쓸 초기 회전값을 저장한다.
        if (headBone) initialHeadRotation = headBone.localRotation;
        if (leftEyeBone) initialLeftEyeRotation = leftEyeBone.localRotation;
        if (rightEyeBone) initialRightEyeRotation = rightEyeBone.localRotation;

        LoadCalibration();
        SubscribeToReceiver();
    }

    private void OnDestroy()
    {
        if (receiver != null)
            receiver.OnDataReceived -= OnMocapPacket;
    }

    private void LateUpdate()
    {
        if (calibrateNow)
        {
            calibrateNow = false;
            PerformCalibration();
        }

        if (!isConnected) return;

        if (receiver != null && receiver.IsReceivingPackets)
        {
            ApplyBlendShapes();
            ApplyHeadRotation();
            ApplyEyeRotations();
        }
        else
        {
            ReturnToNeutral();
        }
    }
    #endregion

    #region 데이터 처리 및 적용
    private void SubscribeToReceiver()
    {
        if (receiver == null)
        {
            Debug.LogError("[iFacialMocap] UDPReceiver가 연결 대상에 지정되지 않았습니다. 인스펙터에서 연결하세요.");
            return;
        }

        receiver.OnDataReceived += OnMocapPacket;
        isConnected = true;
    }

    private void OnMocapPacket(string data)
    {
        poseTracker.ProcessPacket(data, swapLeftRightEye);
    }

    private void ApplyBlendShapes()
    {
        if (faceMeshRenderer == null) return;

        float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, trackingSmoothingSpeed) * Time.deltaTime);
        foreach (KeyValuePair<string, float> kvp in poseTracker.BlendShapes)
        {
            if (blendShapeIndices.TryGetValue(kvp.Key, out int index))
            {
                float currentWeight = faceMeshRenderer.GetBlendShapeWeight(index);
                faceMeshRenderer.SetBlendShapeWeight(index, Mathf.Lerp(currentWeight, kvp.Value, blend));
            }
        }
    }

    private void ApplyHeadRotation()
    {
        if (headBone == null) return;

        // 캘리브레이션 적용 (현재 값 - 기준 값)
        Vector3 finalEuler = poseTracker.HeadEuler - calibrationOffsetEuler;

        finalEuler.x = FacialMocapPoseTracker.NormalizeAngle(finalEuler.x);
        finalEuler.y = FacialMocapPoseTracker.NormalizeAngle(finalEuler.y);
        finalEuler.z = FacialMocapPoseTracker.NormalizeAngle(finalEuler.z);

        finalEuler.x *= rotationMultiplier.x;
        finalEuler.y *= rotationMultiplier.y;
        finalEuler.z *= rotationMultiplier.z;

        finalEuler *= headSensitivity;
        finalEuler += additionalOffset;

        Quaternion neutralRotation = IsValidRotation(initialHeadRotation) ? initialHeadRotation : Quaternion.identity;
        Quaternion targetRotation = neutralRotation * Quaternion.Euler(finalEuler);
        float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, trackingSmoothingSpeed) * Time.deltaTime);
        headBone.localRotation = Quaternion.Slerp(headBone.localRotation, targetRotation, blend);
    }

    private void ApplyEyeRotations()
    {
        float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, trackingSmoothingSpeed) * Time.deltaTime);
        ApplyEyeRotation(leftEyeBone, initialLeftEyeRotation, poseTracker.LeftEyeEuler, blend);
        ApplyEyeRotation(rightEyeBone, initialRightEyeRotation, poseTracker.RightEyeEuler, blend);
    }

    private void ApplyEyeRotation(Transform eyeBone, Quaternion initialRotation, Vector3 receivedEuler, float blend)
    {
        if (eyeBone == null) return;

        Vector3 finalEuler = Vector3.Scale(receivedEuler, eyeRotationMultiplier) * eyeSensitivity;
        finalEuler.x = Mathf.Clamp(finalEuler.x, -Mathf.Abs(eyeRotationLimit.x), Mathf.Abs(eyeRotationLimit.x));
        finalEuler.y = Mathf.Clamp(finalEuler.y, -Mathf.Abs(eyeRotationLimit.y), Mathf.Abs(eyeRotationLimit.y));
        finalEuler.z = Mathf.Clamp(finalEuler.z, -Mathf.Abs(eyeRotationLimit.z), Mathf.Abs(eyeRotationLimit.z));

        Quaternion neutralRotation = IsValidRotation(initialRotation) ? initialRotation : Quaternion.identity;
        Quaternion targetRotation = neutralRotation * Quaternion.Euler(finalEuler);
        eyeBone.localRotation = Quaternion.Slerp(eyeBone.localRotation, targetRotation, blend);
    }

    private void ReturnToNeutral()
    {
        float blend = 1f - Mathf.Exp(-NeutralReturnSpeed * Time.deltaTime);

        if (faceMeshRenderer != null)
        {
            foreach (KeyValuePair<string, float> kvp in poseTracker.BlendShapes)
            {
                if (blendShapeIndices.TryGetValue(kvp.Key, out int index))
                {
                    float currentWeight = faceMeshRenderer.GetBlendShapeWeight(index);
                    faceMeshRenderer.SetBlendShapeWeight(index, Mathf.Lerp(currentWeight, 0f, blend));
                }
            }
        }

        if (headBone != null)
        {
            Quaternion neutralRotation = IsValidRotation(initialHeadRotation) ? initialHeadRotation : Quaternion.identity;
            headBone.localRotation = Quaternion.Slerp(
                headBone.localRotation,
                neutralRotation * Quaternion.Euler(additionalOffset),
                blend);
        }

        ReturnEyeToNeutral(leftEyeBone, initialLeftEyeRotation, blend);
        ReturnEyeToNeutral(rightEyeBone, initialRightEyeRotation, blend);
    }

    private static void ReturnEyeToNeutral(Transform eyeBone, Quaternion initialRotation, float blend)
    {
        if (eyeBone == null) return;

        Quaternion neutralRotation = IsValidRotation(initialRotation) ? initialRotation : Quaternion.identity;
        eyeBone.localRotation = Quaternion.Slerp(eyeBone.localRotation, neutralRotation, blend);
    }

    public void CopyAppliedBlendShapes(List<KeyValuePair<string, float>> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));

        destination.Clear();
        if (faceMeshRenderer == null) return;

        foreach (KeyValuePair<string, float> blendShape in poseTracker.BlendShapes)
        {
            if (!blendShapeIndices.TryGetValue(blendShape.Key, out int index)) continue;
            destination.Add(new KeyValuePair<string, float>(
                blendShape.Key,
                Mathf.Clamp01(faceMeshRenderer.GetBlendShapeWeight(index) / 100f)));
        }
    }
    #endregion

    #region 캘리브레이션
    public void RequestCalibration()
    {
        calibrateNow = true;
        calibration.NoteRequested();
    }

    public void ResetCalibration()
    {
        calibrationOffsetEuler = Vector3.zero;
        rotationMultiplier = DefaultRotationMultiplier;
        headSensitivity = DefaultHeadSensitivity;
        additionalOffset = Vector3.zero;
        calibration.NoteReset();
        Debug.Log("[Calibration] 보정값을 기본값으로 복원했습니다.");
    }

    public void SaveCalibration()
    {
        string profileName = GetCalibrationProfileName();

        try
        {
            var settings = new FacialMocapCalibrationSettings(
                calibrationOffsetEuler,
                rotationMultiplier,
                headSensitivity,
                additionalOffset);
            FacialMocapCalibrationStore.Save(profileName, settings);

            calibration.NoteSaved(profileName);
            Debug.Log($"[Calibration] '{profileName}' 보정값을 저장했습니다.");
        }
        catch (Exception exception)
        {
            calibration.NoteSaveFailed(exception.Message);
            Debug.LogError($"[Calibration] 보정값 저장 실패: {exception.Message}");
        }
    }

    public bool LoadCalibration()
    {
        string profileName = GetCalibrationProfileName();

        try
        {
            if (!FacialMocapCalibrationStore.TryLoad(profileName, out FacialMocapCalibrationSettings settings))
            {
                calibration.NoteSavedValueMissing(profileName);
                return false;
            }

            calibrationOffsetEuler = settings.CalibrationOffsetEuler;
            rotationMultiplier = settings.RotationMultiplier;
            headSensitivity = settings.HeadSensitivity;
            additionalOffset = settings.AdditionalOffset;

            calibration.NoteLoaded(profileName);
            Debug.Log($"[Calibration] '{profileName}' 보정값을 불러왔습니다.");
            return true;
        }
        catch (Exception exception)
        {
            calibration.NoteLoadFailed(exception.Message);
            Debug.LogError($"[Calibration] 보정값 불러오기 실패: {exception.Message}");
            return false;
        }
    }

    private void PerformCalibration()
    {
        if (headBone == null)
        {
            calibration.NoteFailed("머리 뼈 없음");
            Debug.LogWarning("[Calibration] 머리 뼈가 연결되지 않아 보정할 수 없습니다.");
            return;
        }

        if (receiver == null || !receiver.IsReceivingPackets)
        {
            calibration.NoteFailed("정상 패킷 없음");
            Debug.LogWarning("[Calibration] 정상 패킷을 수신 중일 때만 보정할 수 있습니다.");
            return;
        }

        calibrationOffsetEuler = poseTracker.HeadEuler;
        calibration.NoteCalibrated();
        Debug.Log($"[Calibration] 보정 완료. Offset: {calibrationOffsetEuler}");
    }

    private string GetCalibrationProfileName()
    {
        return string.IsNullOrWhiteSpace(calibrationProfileName)
            ? gameObject.name
            : calibrationProfileName.Trim();
    }
    #endregion

    #region 헬퍼 메서드
    private void CacheBlendShapeIndices()
    {
        blendShapeIndices.Clear();
        if (faceMeshRenderer == null || faceMeshRenderer.sharedMesh == null) return;

        Mesh mesh = faceMeshRenderer.sharedMesh;
        for (int index = 0; index < mesh.blendShapeCount; index++)
        {
            AddBlendShapeIndex(mesh.GetBlendShapeName(index), index);
        }

        // "00.이름" 형태의 접두를 벗겨 양쪽 이름으로 모두 찾을 수 있게 한다.
        for (int index = 0; index < mesh.blendShapeCount; index++)
        {
            string fullName = mesh.GetBlendShapeName(index);
            int separatorIndex = fullName.IndexOf('.');
            if (separatorIndex <= 0 ||
                !int.TryParse(fullName.Substring(0, separatorIndex), out _)) continue;

            string normalizedName = fullName.Substring(separatorIndex + 1);
            AddBlendShapeIndex(normalizedName, index);

            if (normalizedName.Length > 1 && normalizedName[0] == 'x')
            {
                AddBlendShapeIndex(normalizedName.Substring(1), index);
            }
        }
    }

    private void AddBlendShapeIndex(string name, int index)
    {
        if (!blendShapeIndices.ContainsKey(name))
        {
            blendShapeIndices.Add(name, index);
        }
    }

    private static bool IsValidRotation(Quaternion rotation)
    {
        return rotation.x != 0f || rotation.y != 0f || rotation.z != 0f || rotation.w != 0f;
    }
    #endregion
}
