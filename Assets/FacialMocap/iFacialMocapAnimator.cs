using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// VRM 1.0 런타임(Vrm10Instance, 실행 순서 11000)이 LateUpdate에서 표정 블렌드셰이프와 눈 뼈를 매 프레임 덮어쓰므로
// 그 뒤에 적용해야 수신 표정이 남는다.
[DefaultExecutionOrder(ExecutionOrder)]
public class iFacialMocapAnimator : MonoBehaviour
{
    public const int ExecutionOrder = 11100;

    // iFacialMocap 머리 각도는 도 단위로 오므로 기본 감도는 1배다.
    private const float DefaultHeadSensitivity = 1f;
    // 원본 각도를 반전 없이 쓰면 고개 좌우·위아래·기울이기가 모두 퍼포머와 같은 쪽으로 움직인다(실기기 측정).
    private static readonly Vector3 DefaultRotationMultiplier = Vector3.one;

    #region 변수 선언
    [Header("설정 조정")]
    [Tooltip("체크하면 내 왼쪽 눈 감을 때 모델도 왼쪽 눈을 감습니다. (체크 해제 시 거울 모드)")]
    public bool swapLeftRightEye = true;

    [Tooltip("얼굴 메시의 표정 이름 체계. 기본은 ARKit 52개 이름(Perfect Sync VRM), MMD 변환 모델은 MmdPreset")]
    public FacialMocapExpressionNaming expressionNaming = FacialMocapExpressionNaming.ArKit;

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
    // 눈 원본 각도는 머리와 부호 기준이 같고(고개를 돌리면 눈이 반대로 돌아 시선을 유지) 모델의 눈·머리 뼈 축도 같아 반전하지 않는다(2026-12-11 실기기 녹화).
    [Tooltip("각 축별 눈 회전 방향. iFacialMocap의 눈 각도는 도 단위로 적용됩니다.")]
    public Vector3 eyeRotationMultiplier = Vector3.one;

    [Tooltip("눈 회전 전체 감도")]
    [Min(0f)]
    public float eyeSensitivity = 1f;

    [Tooltip("비정상 패킷으로 인한 과도한 눈 회전을 막는 축별 제한 각도")]
    public Vector3 eyeRotationLimit = new Vector3(25f, 35f, 15f);

    [Header("떨림 제거 (One Euro 필터)")]
    public FacialMocapSmoothingSettings smoothing = new FacialMocapSmoothingSettings();

    [Tooltip("입력이 끊긴 동안 자동 깜빡임과 호흡을 켭니다.")]
    public bool enableIdleMotion = true;

    [Header("연결 대상")]
    [Tooltip("표정 패킷 공급원(UDPReceiver 또는 FacialMocapPacketReplayer). 비어있으면 수신 데이터를 적용하지 않습니다.")]
    [FormerlySerializedAs("receiver")]
    public MonoBehaviour packetSource;
    public SkinnedMeshRenderer faceMeshRenderer;
    public Transform headBone;
    public Transform leftEyeBone;
    public Transform rightEyeBone;

    private readonly FacialMocapPoseTracker poseTracker = new FacialMocapPoseTracker();
    private readonly FacialMocapCalibrationStatus calibration = new FacialMocapCalibrationStatus();
    private readonly FacialMocapIdleMotion idleMotion = new FacialMocapIdleMotion(Environment.TickCount);
    private readonly Dictionary<string, float> weightTargets = new Dictionary<string, float>();
    // 끊김·재획득 때 기본 자세와 추적 값을 섞는 비율. 표정은 머리보다 2배 빨리(약 0.5초) 따라간다.
    private const float HeadFollowRate = 3f;
    private const float FaceFollowRate = 6f;
    private readonly FacialMocapTrackingWeight headWeight = new FacialMocapTrackingWeight(HeadFollowRate);
    private readonly FacialMocapTrackingWeight faceWeight = new FacialMocapTrackingWeight(FaceFollowRate);

    private IFacialMocapPacketSource source;
    private FacialMocapRigApplier rigApplier;

    public FacialMocapCalibrationStatus Calibration => calibration;

    // 핫키 표정·립싱크·소품 반응을 추적 표정 위에 섞는 층(필터 전에 적용)
    public FacialMocapExpressionLayers ExpressionLayers { get; } = new FacialMocapExpressionLayers();

    // 표정에 추적 값이 반영되는 비율(0~1). 끊기면 서서히 0, 다시 잡히면 서서히 1로 바뀐다.
    public float FaceTrackingWeight => faceWeight.Value;
    #endregion

    #region 유니티 라이프사이클
    private void Start()
    {
        if (faceMeshRenderer == null) faceMeshRenderer = FacialMocapBoneResolver.FindFaceMesh(this);
        if (headBone == null) headBone = FacialMocapBoneResolver.FindHeadBone(this);
        if (leftEyeBone == null) leftEyeBone = FacialMocapBoneResolver.FindEyeBone(this, true);
        if (rightEyeBone == null) rightEyeBone = FacialMocapBoneResolver.FindEyeBone(this, false);

        // 초기 자세를 기준으로 삼으므로 뼈를 찾은 직후에 만든다.
        rigApplier = new FacialMocapRigApplier(faceMeshRenderer, headBone, leftEyeBone, rightEyeBone);

        LoadCalibration();
        SubscribeToSource();
    }

    private void OnDestroy()
    {
        if (source != null)
            source.OnDataReceived -= OnMocapPacket;
    }

    private void LateUpdate()
    {
        if (calibrateNow)
        {
            calibrateNow = false;
            PerformCalibration();
        }

        if (source == null) return;

        // 끊김 판정(공급원의 signalTimeout) 전까지는 마지막 자세를 유지하고, 이후 기본 자세로 서서히 돌아간다.
        // 다시 잡히면 같은 비율로 서서히 추적 값에 섞여 들어간다.
        bool isReceiving = source.IsReceivingPackets;
        headWeight.Advance(isReceiving, Time.deltaTime);
        faceWeight.Advance(isReceiving, Time.deltaTime);
        FacialMocapRigAngles angleTargets = BuildBlendedTargets(Time.time);
        ExpressionLayers.ApplyTo(weightTargets, expressionNaming);
        rigApplier.Apply(weightTargets, angleTargets, Time.deltaTime, smoothing);
    }
    #endregion

    #region 목표값 계산
    private void SubscribeToSource()
    {
        if (packetSource == null)
        {
            Debug.LogError("[iFacialMocap] 표정 패킷 공급원(UDPReceiver 또는 재생기)이 지정되지 않았습니다. 인스펙터에서 연결하세요.");
            return;
        }

        source = packetSource as IFacialMocapPacketSource;
        if (source == null)
        {
            Debug.LogError($"[iFacialMocap] {packetSource.GetType().Name}은(는) 표정 패킷 공급원이 아닙니다. UDPReceiver 또는 FacialMocapPacketReplayer를 연결하세요.");
            return;
        }

        source.OnDataReceived += OnMocapPacket;
    }

    private void OnMocapPacket(string data)
    {
        poseTracker.ProcessPacket(data, swapLeftRightEye, expressionNaming);
    }

    // 마지막으로 받은 추적 값과 기본 자세(자동 깜빡임·호흡 포함)를 머리·표정 비율로 섞은 목표값
    private FacialMocapRigAngles BuildBlendedTargets(float timeSeconds)
    {
        float face = faceWeight.Value;
        float head = headWeight.Value;
        float blinkWeight = enableIdleMotion ? idleMotion.AdvanceBlinkWeight(timeSeconds) : 0f;
        string leftBlink = FacialMocapExpressionRemapper.Remap("eyeBlink_L", false, expressionNaming);
        string rightBlink = FacialMocapExpressionRemapper.Remap("eyeBlink_R", false, expressionNaming);

        weightTargets.Clear();
        foreach (KeyValuePair<string, float> weight in poseTracker.BlendShapes)
        {
            bool isBlink = weight.Key == leftBlink || weight.Key == rightBlink;
            weightTargets[weight.Key] = Mathf.Lerp(isBlink ? blinkWeight : 0f, weight.Value, face);
        }

        // 아직 받은 표정이 없어도 대기 깜빡임은 보이게 한다.
        if (!weightTargets.ContainsKey(leftBlink)) weightTargets[leftBlink] = blinkWeight * (1f - face);
        if (!weightTargets.ContainsKey(rightBlink)) weightTargets[rightBlink] = blinkWeight * (1f - face);

        Vector3 idleHead = additionalOffset;
        if (enableIdleMotion) idleHead.x += FacialMocapIdleMotion.BreathPitch(timeSeconds);

        return new FacialMocapRigAngles(
            Vector3.Lerp(idleHead, CalibratedHeadEuler(), head),
            Vector3.Lerp(Vector3.zero, ClampedEyeEuler(poseTracker.LeftEyeEuler), head),
            Vector3.Lerp(Vector3.zero, ClampedEyeEuler(poseTracker.RightEyeEuler), head));
    }

    // 캘리브레이션 기준을 빼고 축 방향·감도·수동 오프셋을 적용한 머리 각도
    private Vector3 CalibratedHeadEuler()
    {
        Vector3 relativeEuler = poseTracker.HeadEuler - calibrationOffsetEuler;
        var normalizedEuler = new Vector3(
            FacialMocapPoseTracker.NormalizeAngle(relativeEuler.x),
            FacialMocapPoseTracker.NormalizeAngle(relativeEuler.y),
            FacialMocapPoseTracker.NormalizeAngle(relativeEuler.z));

        return Vector3.Scale(normalizedEuler, rotationMultiplier) * headSensitivity + additionalOffset;
    }

    private Vector3 ClampedEyeEuler(Vector3 receivedEuler)
    {
        Vector3 euler = Vector3.Scale(receivedEuler, eyeRotationMultiplier) * eyeSensitivity;
        return new Vector3(
            Mathf.Clamp(euler.x, -Mathf.Abs(eyeRotationLimit.x), Mathf.Abs(eyeRotationLimit.x)),
            Mathf.Clamp(euler.y, -Mathf.Abs(eyeRotationLimit.y), Mathf.Abs(eyeRotationLimit.y)),
            Mathf.Clamp(euler.z, -Mathf.Abs(eyeRotationLimit.z), Mathf.Abs(eyeRotationLimit.z)));
    }

    // 보정·좌우 교환·필터까지 마친 현재 값을 ARKit 고정 순서로 복사한다(네트워크 송신용). 아직 적용 전이면 false.
    public bool TryCopyNetworkFrame(float[] arKitWeights, out FacialMocapRigAngles angles)
    {
        angles = default;
        if (rigApplier == null) return false;

        IReadOnlyList<string> avatarNames = FacialMocapExpressionRemapper.AvatarNamesInArKitOrder(expressionNaming);
        angles = rigApplier.CopyFilteredFrame(avatarNames, arKitWeights);
        return true;
    }

    public void CopyAppliedBlendShapes(List<KeyValuePair<string, float>> destination)
    {
        if (destination == null) throw new ArgumentNullException(nameof(destination));

        if (rigApplier == null)
        {
            destination.Clear();
            return;
        }

        rigApplier.CopyAppliedWeights(destination);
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

        if (source == null || !source.IsReceivingPackets)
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
}
