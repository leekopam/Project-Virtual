using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

public class UDPReceiver : MonoBehaviour, IFacialMocapPacketSource
{
    private const float StreamingRequestRetryInterval = 2f;

    private readonly UdpReceiveDiagnostics diagnostics = new UdpReceiveDiagnostics();
    private readonly UdpReceiveTransport transport;
    private readonly List<string> warningsScratch = new List<string>();

    public UDPReceiver()
    {
        transport = new UdpReceiveTransport(diagnostics);
    }

    [Header("연결 설정")]
    [Tooltip("수신할 포트 번호 (iFacialMocap 기본값: 49983)")]
    public int port = 49983;

    [Tooltip("특정 IP 주소만 허용 (비어있으면 모든 IP 허용)")]
    public string targetIPAddress = "";

    [Tooltip("직접 UDP 연결에 사용할 iPhone IP. 비어있으면 기존 외부 송신 데이터만 기다립니다.")]
    public string iPhoneIPAddress = "";

    [Tooltip("수신 대기 또는 신호 끊김 상태에서 iFacialMocap 시작 요청을 자동으로 다시 보냅니다.")]
    public bool autoRequestStreaming = true;

    [Tooltip("최초 정상 송신 IP를 잠그고 다른 송신자의 패킷을 무시합니다.")]
    public bool lockFirstSender = true;

    [Tooltip("이 시간 동안 패킷이 없으면 신호 끊김으로 처리합니다.")]
    [Min(0.1f)]
    public float signalTimeout = 1.0f;

    [Header("최근 데이터")]
    [Tooltip("가장 최근에 적용한 정상 패킷")]
    [TextArea(5, 20)]
    public string receivedLog = "수신 기록 없음";

    public event Action<string> OnDataReceived;

    public UdpReceiveDiagnostics Diagnostics => diagnostics;
    public bool IsRunning => transport.IsRunning;
    public bool IsReceivingPackets => diagnostics.IsReceiving;

    private float nextStreamingRequestRealtime;

    private void Start()
    {
        StartConnection();
    }

    private void Update()
    {
        diagnostics.UpdatePacketsPerSecond(Time.realtimeSinceStartup);
        FlushDiagnosticsLog();
        RetryStreamingRequestIfNeeded();

        if (transport.TryTakeLatest(out UdpMocapPacketFrame frame))
        {
            ApplyLatestPacket(frame);
        }

        if (diagnostics.TryTakeFatalError(out string receiveError))
        {
            HandleReceiveError(receiveError);
            return;
        }

        if (diagnostics.IsReceiving &&
            diagnostics.SecondsSinceLastPacket(Time.realtimeSinceStartup) > Mathf.Max(0.1f, signalTimeout))
        {
            diagnostics.SetState(
                UdpReceiveState.SignalLost,
                $"{signalTimeout:0.##}초 동안 정상 패킷이 없습니다.");
            Debug.LogWarning($"[UDP] {signalTimeout:0.##}초 동안 패킷이 없어 신호가 끊겼습니다.");
        }
    }

    private void OnApplicationQuit()
    {
        StopConnection();
    }

    private void OnDestroy()
    {
        StopConnection();
    }

    #region 연결 제어
    public void StartConnection()
    {
        if (transport.IsRunning) return;

        transport.Stop();
        diagnostics.ResetSession(
            lockFirstSender,
            !string.IsNullOrWhiteSpace(iPhoneIPAddress),
            Time.realtimeSinceStartup);

        if (port < IPEndPoint.MinPort || port > IPEndPoint.MaxPort)
        {
            FailStart($"포트 번호는 {IPEndPoint.MinPort}~{IPEndPoint.MaxPort} 범위여야 합니다.");
            return;
        }

        if (!TryResolveTargetIPAddress(out string allowedSenderIP))
        {
            FailStart($"허용 IP 주소 형식이 올바르지 않습니다: {targetIPAddress}");
            return;
        }

        if (!TryResolveIPAddress(iPhoneIPAddress, out _))
        {
            FailStart($"iPhone IP 주소 형식이 올바르지 않습니다: {iPhoneIPAddress}");
            return;
        }

        try
        {
            transport.Start(port, allowedSenderIP, lockFirstSender);

            diagnostics.SetState(UdpReceiveState.Waiting, $"{port}번 포트에서 정상 패킷을 기다리는 중입니다.");
            Debug.Log($"[UDP] {port}번 포트에서 수신 대기를 시작합니다.");
            if (autoRequestStreaming && !string.IsNullOrWhiteSpace(iPhoneIPAddress))
                RequestStreaming();
        }
        catch (SocketException exception)
        {
            FailStart(UdpReceiveDiagnostics.FormatSocketError(exception));
        }
        catch (Exception exception)
        {
            FailStart($"수신 시작에 실패했습니다: {exception.Message}");
        }
    }

    public void StopConnection()
    {
        bool wasActive = transport.IsRunning || transport.HasSocket;
        transport.Stop();

        diagnostics.NoteStopped("사용자가 수신을 중지했습니다.");
        receivedLog = "수신 기록 없음";

        if (wasActive)
            Debug.Log("[UDP] 연결을 종료합니다.");
    }

    public void RestartConnection()
    {
        StopConnection();
        StartConnection();
    }

    public bool RequestStreaming()
    {
        if (!transport.IsRunning)
        {
            diagnostics.NoteStreamingRequestFailed("수신이 중지됨");
            return false;
        }

        if (!TryResolveIPAddress(iPhoneIPAddress, out IPAddress iPhoneAddress) || iPhoneAddress == null)
        {
            diagnostics.NoteStreamingRequestFailed("iPhone IP 확인 필요");
            return false;
        }

        nextStreamingRequestRealtime = Time.realtimeSinceStartup + StreamingRequestRetryInterval;

        try
        {
            if (!transport.HasSocket)
            {
                diagnostics.NoteStreamingRequestFailed("수신 소켓 확인 필요");
                return false;
            }

            transport.SendStreamingRequest(iPhoneAddress, port);
            diagnostics.NoteStreamingRequestSent($"요청 전송 완료: {iPhoneAddress}:{port}");
            return true;
        }
        catch (Exception exception)
        {
            diagnostics.NoteStreamingRequestFailed(exception.Message);
            Debug.LogWarning($"[UDP] iFacialMocap 시작 요청 실패: {exception.Message}");
            return false;
        }
    }
    #endregion

    #region 메인 스레드 적용
    private void ApplyLatestPacket(UdpMocapPacketFrame frame)
    {
        double packetAgeSeconds = Math.Max(0d, (DateTime.UtcNow - frame.ReceivedUtc).TotalSeconds);
        float adjustedRealtime = Time.realtimeSinceStartup - (float)packetAgeSeconds;

        bool firstPacket = diagnostics.NoteApplied(frame, adjustedRealtime);
        receivedLog = frame.Data;

        if (firstPacket)
            Debug.Log($"[UDP] {frame.SenderIPAddress}로부터 정상 패킷 수신을 시작했습니다.");

        OnDataReceived?.Invoke(frame.Data);
    }

    private void FlushDiagnosticsLog()
    {
        diagnostics.DrainWarnings(warningsScratch);
        foreach (string warning in warningsScratch)
            Debug.LogWarning($"[UDP] {warning}");
        warningsScratch.Clear();
    }

    private void RetryStreamingRequestIfNeeded()
    {
        if (!transport.IsRunning || !autoRequestStreaming || string.IsNullOrWhiteSpace(iPhoneIPAddress)) return;
        if (diagnostics.State != UdpReceiveState.Waiting && diagnostics.State != UdpReceiveState.SignalLost) return;
        if (Time.realtimeSinceStartup < nextStreamingRequestRealtime) return;

        RequestStreaming();
    }

    private void HandleReceiveError(string error)
    {
        transport.Stop();
        diagnostics.SetPortError(error);
        Debug.LogError($"[UDP] {error}");
    }

    private void FailStart(string detail)
    {
        transport.Stop();
        diagnostics.SetPortError(detail);
        Debug.LogError($"[UDP] {detail}");
    }
    #endregion

    #region 설정 검증
    private bool TryResolveTargetIPAddress(out string resolvedIPAddress)
    {
        string input = targetIPAddress?.Trim();
        if (string.IsNullOrEmpty(input))
        {
            resolvedIPAddress = "";
            return true;
        }

        if (IPAddress.TryParse(input, out IPAddress parsedAddress))
        {
            resolvedIPAddress = parsedAddress.ToString();
            return true;
        }

        resolvedIPAddress = "";
        return false;
    }

    private static bool TryResolveIPAddress(string value, out IPAddress address)
    {
        string input = value?.Trim();
        if (string.IsNullOrEmpty(input))
        {
            address = null;
            return true;
        }

        return IPAddress.TryParse(input, out address);
    }
    #endregion
}
