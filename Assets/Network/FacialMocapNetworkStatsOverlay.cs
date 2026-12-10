// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Statistics;
using UnityEngine;

// 화면 왼쪽 위에 지연(RTT), 송수신 대역폭(10초 평균), 손실률을 표시한다. F1로 숨기거나 다시 보인다.
// 손실률은 호스트가 재생 입력에 건 모의 손실의 실측값이다. 실시간 UDP 패킷에는 순번이 없어 손실을 셀 수 없다.
public sealed class FacialMocapNetworkStatsOverlay : MonoBehaviour
{
    private const float AverageWindowSeconds = 10f;
    private const double BytesPerKilobyte = 1024d;
    private const double MillisecondsPerSecond = 1000d;
    private static readonly Rect PanelArea = new Rect(10f, 10f, 360f, 115f);

    public FacialMocapNetworkSession session;

    [Tooltip("손실률을 읽을 재생기. 비우면 손실률은 '측정 불가'로 표시한다.")]
    public FacialMocapPacketReplayer replayer;

    public bool visible = true;
    public KeyCode toggleKey = KeyCode.F1;

    private readonly FacialMocapRollingWindow sentBytes = new FacialMocapRollingWindow(AverageWindowSeconds);
    private readonly FacialMocapRollingWindow receivedBytes = new FacialMocapRollingWindow(AverageWindowSeconds);

    public bool IsConnected { get; private set; }
    public bool IsHost { get; private set; }
    public int PlayerCount { get; private set; }
    public double RttMilliseconds { get; private set; }
    public double SentKilobytesPerSecond => sentBytes.PerSecond(Time.realtimeSinceStartup) / BytesPerKilobyte;
    public double ReceivedKilobytesPerSecond => receivedBytes.PerSecond(Time.realtimeSinceStartup) / BytesPerKilobyte;

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey)) visible = !visible;

        NetworkRunner runner = session != null ? session.Runner : null;
        IsConnected = runner != null && runner.IsRunning;
        if (!IsConnected) return;

        IsHost = runner.IsServer;
        PlayerCount = runner.ActivePlayers.Count();
        RttMilliseconds = runner.GetPlayerRtt(runner.LocalPlayer) * MillisecondsPerSecond;
        SampleBandwidth(runner);
    }

    // ponytail: Fusion 통계 스냅샷 값을 Unity 프레임마다 더한 근사값이다. 정밀 측정이 필요하면 Fusion 통계 화면과 대조한다.
    private void SampleBandwidth(NetworkRunner runner)
    {
        if (!runner.TryGetFusionStatistics(out FusionStatisticsManager statistics)) return;

        Dictionary<FusionStatType, float> stats = statistics.SimulationSnapshot.Stats;
        float now = Time.realtimeSinceStartup;
        sentBytes.Add(now, stats.GetValueOrDefault(FusionStatType.OutBandwidth, 0f));
        receivedBytes.Add(now, stats.GetValueOrDefault(FusionStatType.InBandwidth, 0f));
    }

    public string LossText()
    {
        bool hasReplayLoss = IsHost && replayer != null && replayer.isActiveAndEnabled;
        if (hasReplayLoss) return $"{replayer.ObservedLossPercent:F1}% (입력 구간 모의 {replayer.simulatedLossPercent:F0}%)";
        return IsHost ? "측정 불가(실시간 UDP에는 순번 없음)" : "호스트 화면에서 표시";
    }

    // 화면 표시와 검증 로그가 같은 문장을 쓰도록 한 곳에서 만든다.
    public string Describe(string separator)
    {
        if (!IsConnected) return "세션 대기 중";

        return $"역할: {(IsHost ? "호스트" : "클라이언트")} / 인원 {PlayerCount}{separator}" +
               $"지연(RTT): {RttMilliseconds:F0}ms{separator}" +
               $"송신 {SentKilobytesPerSecond:F2}KB/s / 수신 {ReceivedKilobytesPerSecond:F2}KB/s (10초 평균){separator}" +
               $"손실률: {LossText()}";
    }

    private void OnGUI()
    {
        if (!visible) return;
        GUI.Box(PanelArea, Describe("\n") + "\nF1 표시 전환 / 1·2·3 카메라 전환");
    }
}
#endif
