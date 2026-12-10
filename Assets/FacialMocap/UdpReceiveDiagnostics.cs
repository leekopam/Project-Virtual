using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;

public enum UdpReceiveState
{
    Stopped,
    Waiting,
    Receiving,
    SignalLost,
    PortError
}

// 수신 상태·누적 카운터·표시 문자열을 관리한다. 수신 스레드와 메인 스레드 양쪽에서 갱신된다.
public sealed class UdpReceiveDiagnostics
{
    private const string StoppedDetail = "수신이 중지되어 있습니다.";

    private readonly object syncRoot = new object();
    private readonly List<string> pendingWarnings = new List<string>();
    private string pendingFatalError;

    private UdpReceiveState state = UdpReceiveState.Stopped;
    private string statusDetail = StoppedDetail;
    private DateTime? lastReceivedUtc;
    private float lastReceivedRealtime = float.NegativeInfinity;
    private string lastSenderIPAddress = "수신 기록 없음";
    private string lockedSenderIPAddress = "잠금되지 않음";
    private string senderWarning = "없음";
    private float packetsPerSecond;
    private float lastPpsSampleRealtime = -1f;
    private long lastPpsPacketCount;
    private string streamingRequestStatus = "iPhone IP 미설정";
    private DateTime? lastStreamingRequestUtc;

    private long totalReceived;
    private long totalApplied;
    private long totalIgnored;
    private long totalInvalid;
    private long totalSuperseded;
    private long totalStreamingRequests;

    public UdpReceiveState State => state;
    public bool IsReceiving => state == UdpReceiveState.Receiving;
    public string StreamingRequestStatus => streamingRequestStatus;

    public void NoteReceived()
    {
        Interlocked.Increment(ref totalReceived);
    }

    // 첫 정상 패킷이면 true를 반환해 호출자가 로그를 남기게 한다.
    public bool NoteApplied(UdpMocapPacketFrame frame, float adjustedRealtime)
    {
        bool wasReceiving = state == UdpReceiveState.Receiving;
        bool statusChanged = !wasReceiving ||
                             !string.Equals(lastSenderIPAddress, frame.SenderIPAddress, StringComparison.Ordinal);

        lastReceivedRealtime = adjustedRealtime;
        lastReceivedUtc = frame.ReceivedUtc;
        lastSenderIPAddress = frame.SenderIPAddress;
        lockedSenderIPAddress = frame.LockedSenderIPAddress;
        senderWarning = "없음";
        Interlocked.Increment(ref totalApplied);

        if (statusChanged)
        {
            streamingRequestStatus = $"수신 응답 확인: {frame.SenderIPAddress}";
            SetState(UdpReceiveState.Receiving, $"{frame.SenderIPAddress}의 최신 패킷을 적용 중입니다.");
        }

        return !wasReceiving;
    }

    public void NoteIgnored()
    {
        Interlocked.Increment(ref totalIgnored);
    }

    public void NoteInvalid()
    {
        Interlocked.Increment(ref totalInvalid);
    }

    public void NoteSuperseded()
    {
        Interlocked.Increment(ref totalSuperseded);
    }

    public void NoteStreamingRequestSent(string detail)
    {
        lastStreamingRequestUtc = DateTime.UtcNow;
        Interlocked.Increment(ref totalStreamingRequests);
        streamingRequestStatus = detail;
    }

    public void NoteStreamingRequestFailed(string reason)
    {
        streamingRequestStatus = $"요청 실패: {reason}";
    }

    public void SetState(UdpReceiveState nextState, string detail)
    {
        state = nextState;
        statusDetail = detail;
    }

    public void SetPortError(string detail)
    {
        packetsPerSecond = 0f;
        SetState(UdpReceiveState.PortError, detail);
    }

    public void NoteStopped(string detail)
    {
        lock (syncRoot)
        {
            pendingWarnings.Clear();
            pendingFatalError = null;
        }

        packetsPerSecond = 0f;
        SetState(UdpReceiveState.Stopped, detail);
    }

    public void ResetSession(bool lockFirstSender, bool hasIphoneIP, float now)
    {
        lock (syncRoot)
        {
            pendingWarnings.Clear();
            pendingFatalError = null;
        }

        state = UdpReceiveState.Stopped;
        statusDetail = StoppedDetail;
        lastReceivedRealtime = float.NegativeInfinity;
        lastReceivedUtc = null;
        lastSenderIPAddress = "수신 기록 없음";
        lockedSenderIPAddress = lockFirstSender ? "정상 패킷 대기 중" : "잠금 사용 안 함";
        senderWarning = "없음";
        packetsPerSecond = 0f;
        lastPpsPacketCount = Interlocked.Read(ref totalReceived);
        lastPpsSampleRealtime = now;
        lastStreamingRequestUtc = null;
        streamingRequestStatus = hasIphoneIP ? "시작 요청 대기 중" : "iPhone IP 미설정";
    }

    public void UpdatePacketsPerSecond(float now)
    {
        float elapsed = now - lastPpsSampleRealtime;
        if (lastPpsSampleRealtime < 0f)
        {
            lastPpsSampleRealtime = now;
            lastPpsPacketCount = Interlocked.Read(ref totalReceived);
            return;
        }
        if (elapsed < 0.5f) return;

        long currentPacketCount = Interlocked.Read(ref totalReceived);
        packetsPerSecond = (currentPacketCount - lastPpsPacketCount) / elapsed;
        lastPpsPacketCount = currentPacketCount;
        lastPpsSampleRealtime = now;
    }

    public float SecondsSinceLastPacket(float now)
    {
        return float.IsNegativeInfinity(lastReceivedRealtime)
            ? float.PositiveInfinity
            : Math.Max(0f, now - lastReceivedRealtime);
    }

    public void QueueSenderWarning(string warning)
    {
        lock (syncRoot)
        {
            pendingWarnings.Add(warning);
        }
    }

    // 보관된 경고를 모두 꺼내 최신 건을 현재 경고로 반영한다.
    public void DrainWarnings(List<string> destination)
    {
        lock (syncRoot)
        {
            if (pendingWarnings.Count == 0) return;
            destination.AddRange(pendingWarnings);
            senderWarning = pendingWarnings[pendingWarnings.Count - 1];
            pendingWarnings.Clear();
        }
    }

    public void QueueFatalError(string error)
    {
        lock (syncRoot)
        {
            pendingFatalError = error;
        }
    }

    public bool TryTakeFatalError(out string error)
    {
        lock (syncRoot)
        {
            error = pendingFatalError;
            pendingFatalError = null;
            return !string.IsNullOrEmpty(error);
        }
    }

    public UdpReceiveSnapshot TakeSnapshot(float now)
    {
        return new UdpReceiveSnapshot(
            state,
            StatusText(state),
            statusDetail,
            lastReceivedUtc.HasValue
                ? lastReceivedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff")
                : "수신 기록 없음",
            SecondsSinceLastPacket(now),
            packetsPerSecond,
            lastSenderIPAddress,
            lockedSenderIPAddress,
            senderWarning,
            Interlocked.Read(ref totalReceived),
            Interlocked.Read(ref totalApplied),
            Interlocked.Read(ref totalIgnored),
            Interlocked.Read(ref totalInvalid),
            Interlocked.Read(ref totalSuperseded),
            streamingRequestStatus,
            lastStreamingRequestUtc.HasValue
                ? lastStreamingRequestUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff")
                : "요청 기록 없음",
            Interlocked.Read(ref totalStreamingRequests));
    }

    public static string StatusText(UdpReceiveState value)
    {
        switch (value)
        {
            case UdpReceiveState.Waiting: return "대기 중";
            case UdpReceiveState.Receiving: return "수신 중";
            case UdpReceiveState.SignalLost: return "신호 끊김";
            case UdpReceiveState.PortError: return "포트 오류";
            default: return "중지됨";
        }
    }

    public static string FormatSocketError(SocketException exception)
    {
        switch (exception.SocketErrorCode)
        {
            case SocketError.AddressAlreadyInUse:
                return "포트가 이미 다른 프로그램에서 사용 중입니다.";
            case SocketError.AccessDenied:
                return "포트를 열 권한이 없습니다.";
            case SocketError.AddressNotAvailable:
                return "현재 장치에서 사용할 수 없는 네트워크 주소입니다.";
            default:
                return $"소켓 오류가 발생했습니다: {exception.Message}";
        }
    }
}

// 한 시점의 진단 표시값 묶음. 인스펙터·HUD 표시용 불변 스냅샷이다.
public readonly struct UdpReceiveSnapshot
{
    public UdpReceiveSnapshot(
        UdpReceiveState state,
        string statusText,
        string statusDetail,
        string lastReceivedAt,
        float secondsSinceLastPacket,
        float packetsPerSecond,
        string senderIPAddress,
        string lockedSenderIPAddress,
        string senderWarning,
        long totalReceivedPackets,
        long totalAppliedPackets,
        long totalIgnoredPackets,
        long totalInvalidPackets,
        long totalSupersededPackets,
        string streamingRequestStatus,
        string lastStreamingRequestAt,
        long totalStreamingRequests)
    {
        State = state;
        StatusText = statusText;
        StatusDetail = statusDetail;
        LastReceivedAt = lastReceivedAt;
        SecondsSinceLastPacket = secondsSinceLastPacket;
        PacketsPerSecond = packetsPerSecond;
        SenderIPAddress = senderIPAddress;
        LockedSenderIPAddress = lockedSenderIPAddress;
        SenderWarning = senderWarning;
        TotalReceivedPackets = totalReceivedPackets;
        TotalAppliedPackets = totalAppliedPackets;
        TotalIgnoredPackets = totalIgnoredPackets;
        TotalInvalidPackets = totalInvalidPackets;
        TotalSupersededPackets = totalSupersededPackets;
        StreamingRequestStatus = streamingRequestStatus;
        LastStreamingRequestAt = lastStreamingRequestAt;
        TotalStreamingRequests = totalStreamingRequests;
        // iFacialMocap 패킷에 송신 타임스탬프가 없어 지연은 계산할 수 없다.
        EstimatedLatency = "측정 불가 (송신 타임스탬프 없음)";
    }

    public UdpReceiveState State { get; }
    public bool IsReceiving => State == UdpReceiveState.Receiving;
    public string StatusText { get; }
    public string StatusDetail { get; }
    public string LastReceivedAt { get; }
    public float SecondsSinceLastPacket { get; }
    public float PacketsPerSecond { get; }
    public string SenderIPAddress { get; }
    public string LockedSenderIPAddress { get; }
    public string SenderWarning { get; }
    public long TotalReceivedPackets { get; }
    public long TotalAppliedPackets { get; }
    public long TotalIgnoredPackets { get; }
    public long TotalInvalidPackets { get; }
    public long TotalSupersededPackets { get; }
    public string StreamingRequestStatus { get; }
    public string LastStreamingRequestAt { get; }
    public long TotalStreamingRequests { get; }
    public string EstimatedLatency { get; }
}
