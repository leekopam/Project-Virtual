using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Statistics;
using UnityEngine;

// 실제 접속 검증용 상태 기록: 일정 간격으로 인원·RTT·송수신 대역폭·받은 머리 각도·프레임당 최대 머리 변화를 로그로 남긴다.
// 실행 인자(없으면 아무 동작도 바꾸지 않음):
//   -smoke-seconds 30 : 지정 시간 뒤 종료
//   -smoke-loss 10    : 호스트 입력(재생기)에서 패킷을 지정 비율(%)만큼 버림(PRD 손실 내성 비교의 입력 구간 대체)
public sealed class FacialMocapNetworkSmokeReport : MonoBehaviour
{
    private const string SecondsArgument = "-smoke-seconds";
    private const string LossArgument = "-smoke-loss";
    private const float ReportIntervalSeconds = 2f;
    private const double BytesPerKilobyte = 1024d;

    public FacialMocapNetworkSession session;
    public FacialMocapPacketReplayer replayer;

    private float quitAtRealtime = float.PositiveInfinity;
    private float nextReportRealtime;
    private double sentBytes;
    private double receivedBytes;
    private float measureStartRealtime = float.NaN;
    private FacialMocapHeadStepMeter headStepMeter;

    private void Start()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        if (TryReadFloat(arguments, SecondsArgument, out float seconds))
            quitAtRealtime = Time.realtimeSinceStartup + seconds;
        if (replayer != null && TryReadFloat(arguments, LossArgument, out float lossPercent))
            replayer.simulatedLossPercent = lossPercent;
    }

    private void Update()
    {
        NetworkRunner runner = session != null ? session.Runner : null;
        bool isRunning = runner != null && runner.IsRunning;
        if (isRunning) AccumulateBandwidth(runner);

        if (Time.realtimeSinceStartup >= nextReportRealtime)
        {
            nextReportRealtime = Time.realtimeSinceStartup + ReportIntervalSeconds;
            Report(runner, isRunning);
        }

        if (Time.realtimeSinceStartup >= quitAtRealtime)
        {
            Report(runner, isRunning);
            Application.Quit();
        }
    }

    // ponytail: Fusion 통계 스냅샷을 Unity 프레임마다 더하는 근사값이다. 정밀 측정이 필요하면 Fusion 통계 화면 값과 대조한다.
    private void AccumulateBandwidth(NetworkRunner runner)
    {
        if (!runner.TryGetFusionStatistics(out FusionStatisticsManager statistics)) return;

        if (float.IsNaN(measureStartRealtime)) measureStartRealtime = Time.realtimeSinceStartup;
        sentBytes += statistics.SimulationSnapshot.Stats.GetValueOrDefault(FusionStatType.OutBandwidth, 0);
        receivedBytes += statistics.SimulationSnapshot.Stats.GetValueOrDefault(FusionStatType.InBandwidth, 0);
    }

    private void Report(NetworkRunner runner, bool isRunning)
    {
        if (!isRunning)
        {
            Debug.Log("[NetSmoke] 세션 대기 중");
            return;
        }

        var avatar = FindObjectOfType<FacialMocapNetworkAvatar>();
        AttachHeadStepMeter(avatar);
        string head = avatar != null ? avatar.LastReceivedHead.ToString("F2") : "아바타 없음";
        string maxStep = headStepMeter != null ? headStepMeter.MaxStepDegrees.ToString("F3") : "-";
        double elapsed = float.IsNaN(measureStartRealtime) ? 0d : Time.realtimeSinceStartup - measureStartRealtime;
        double sentKbps = elapsed > 0d ? sentBytes / BytesPerKilobyte / elapsed : 0d;
        double receivedKbps = elapsed > 0d ? receivedBytes / BytesPerKilobyte / elapsed : 0d;
        double rttMs = runner.GetPlayerRtt(runner.LocalPlayer) * 1000d;

        Debug.Log($"[NetSmoke] 역할={(runner.IsServer ? "호스트" : "클라이언트")} 인원={runner.ActivePlayers.Count()} " +
                  $"RTT={rttMs:F0}ms 송신={sentKbps:F2}KB/s 수신={receivedKbps:F2}KB/s " +
                  $"받은머리={head} 프레임당최대머리변화={maxStep}도");
    }

    // 클라이언트 아바타가 생기면 머리 뼈에 측정기를 한 번 붙인다.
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
               float.TryParse(arguments[index + 1], System.Globalization.NumberStyles.Float,
                   System.Globalization.CultureInfo.InvariantCulture, out value);
    }
}
