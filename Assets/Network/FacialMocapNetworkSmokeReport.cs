// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using System.Globalization;
using UnityEngine;

// 실제 접속 검증용 상태 기록: 화면 표시(FacialMocapNetworkStatsOverlay)와 같은 값에 받은 머리 각도·프레임당 최대 머리 변화·카메라 번호를 더해 로그로 남긴다.
// 실행 인자(없으면 아무 동작도 바꾸지 않음):
//   -smoke-seconds 30       : 지정 시간 뒤 종료
//   -smoke-loss 10          : 호스트 입력(재생기)에서 패킷을 지정 비율(%)만큼 버림(PRD 손실 내성 비교의 입력 구간 대체)
//   -smoke-camera-cycle 6   : 지정 간격(초)마다 다음 카메라로 바꿔 달라고 호스트에 요청
public sealed class FacialMocapNetworkSmokeReport : MonoBehaviour
{
    private const string SecondsArgument = "-smoke-seconds";
    private const string LossArgument = "-smoke-loss";
    private const string CameraCycleArgument = "-smoke-camera-cycle";
    private const float ReportIntervalSeconds = 2f;

    public FacialMocapNetworkStatsOverlay overlay;
    public FacialMocapPacketReplayer replayer;

    private float quitAtRealtime = float.PositiveInfinity;
    private float cameraCycleSeconds = float.PositiveInfinity;
    private float nextReportRealtime;
    private float nextCameraRequestRealtime;
    private FacialMocapHeadStepMeter headStepMeter;
    private FacialMocapNetworkAvatar avatar;

    private void Start()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        if (TryReadFloat(arguments, SecondsArgument, out float seconds))
            quitAtRealtime = Time.realtimeSinceStartup + seconds;
        if (replayer != null && TryReadFloat(arguments, LossArgument, out float lossPercent))
            replayer.simulatedLossPercent = lossPercent;
        if (TryReadFloat(arguments, CameraCycleArgument, out float cycleSeconds))
            cameraCycleSeconds = cycleSeconds;
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (avatar == null) avatar = FindObjectOfType<FacialMocapNetworkAvatar>();
        var director = avatar != null ? avatar.GetComponent<FacialMocapCameraDirector>() : null;
        RequestCameraCycle(director, now);

        if (now >= nextReportRealtime)
        {
            nextReportRealtime = now + ReportIntervalSeconds;
            Report(avatar, director);
        }

        if (now >= quitAtRealtime)
        {
            Report(avatar, director);
            Application.Quit();
        }
    }

    private void RequestCameraCycle(FacialMocapCameraDirector director, float now)
    {
        bool isCycleDue = director != null && director.Object != null && director.Object.IsValid && now >= nextCameraRequestRealtime;
        if (!isCycleDue || float.IsPositiveInfinity(cameraCycleSeconds)) return;

        nextCameraRequestRealtime = now + cameraCycleSeconds;
        int next = (director.CameraIndex + 1) % FacialMocapCameraDirector.CameraKeyCount;
        director.RequestCamera(next);
        Debug.Log($"[NetSmoke] 카메라 {next + 1}번 요청");
    }

    private void Report(FacialMocapNetworkAvatar avatar, FacialMocapCameraDirector director)
    {
        AttachHeadStepMeter(avatar);
        string head = avatar != null ? avatar.LastReceivedHead.ToString("F2") : "아바타 없음";
        string maxStep = headStepMeter != null ? headStepMeter.MaxStepDegrees.ToString("F3") : "-";
        bool hasSpawnedDirector = director != null && director.Object != null && director.Object.IsValid;
        string camera = hasSpawnedDirector ? $"{director.CameraIndex + 1}번(화면 {director.AppliedIndex + 1}번)" : "-";
        string status = overlay != null ? overlay.Describe(" | ") : "표시 컴포넌트 없음";
        Debug.Log($"[NetSmoke] {status} | 받은머리={head} | 프레임당최대머리변화={maxStep}도 | 카메라={camera}");
    }

    // 아바타가 생기면 머리 뼈에 측정기를 한 번 붙인다.
    private void AttachHeadStepMeter(FacialMocapNetworkAvatar avatar)
    {
        bool canAttach = headStepMeter == null && avatar != null && avatar.animator != null && avatar.animator.headBone != null;
        if (!canAttach) return;

        headStepMeter = avatar.gameObject.AddComponent<FacialMocapHeadStepMeter>();
        headStepMeter.head = avatar.animator.headBone;
    }

    private static bool TryReadFloat(string[] arguments, string name, out float value)
    {
        value = 0f;
        int index = System.Array.IndexOf(arguments, name);
        return index >= 0 && index + 1 < arguments.Length &&
               float.TryParse(arguments[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
#endif
