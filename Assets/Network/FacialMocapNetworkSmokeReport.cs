using System.Linq;
using UnityEngine;

// 실제 접속 검증용 상태 기록: 일정 간격으로 접속 인원·RTT·받은 머리 각도를 로그로 남기고, 지정 시간이 지나면 종료한다.
// 실행 인자 "-smoke-seconds 30"이 있을 때만 자동 종료하므로 일반 실행에는 영향이 없다.
public sealed class FacialMocapNetworkSmokeReport : MonoBehaviour
{
    private const string SecondsArgument = "-smoke-seconds";
    private const float ReportIntervalSeconds = 2f;

    public FacialMocapNetworkSession session;

    private float quitAtRealtime = float.PositiveInfinity;
    private float nextReportRealtime;

    private void Start()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(arguments, SecondsArgument);
        if (index >= 0 && index + 1 < arguments.Length && float.TryParse(arguments[index + 1], out float seconds))
            quitAtRealtime = Time.realtimeSinceStartup + seconds;
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup >= nextReportRealtime)
        {
            nextReportRealtime = Time.realtimeSinceStartup + ReportIntervalSeconds;
            Report();
        }

        if (Time.realtimeSinceStartup >= quitAtRealtime)
        {
            Report();
            Application.Quit();
        }
    }

    private void Report()
    {
        var runner = session != null ? session.Runner : null;
        if (runner == null || !runner.IsRunning)
        {
            Debug.Log("[NetSmoke] 세션 대기 중");
            return;
        }

        var avatar = FindObjectOfType<FacialMocapNetworkAvatar>();
        string head = avatar != null ? avatar.LastReceivedHead.ToString("F2") : "아바타 없음";
        double rttMs = runner.GetPlayerRtt(runner.LocalPlayer) * 1000d;
        Debug.Log($"[NetSmoke] 역할={(runner.IsServer ? "호스트" : "클라이언트")} 인원={runner.ActivePlayers.Count()} RTT={rttMs:F0}ms 받은머리={head}");
    }
}
