using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// UDP 소켓·수신 스레드·최신 프레임 버퍼·송신자 필터를 소유한다. Unity API 없이 동작한다.
public sealed class UdpReceiveTransport
{
    private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

    private readonly UdpReceiveDiagnostics diagnostics;
    private readonly LatestMocapPacketBuffer latestPacketBuffer = new LatestMocapPacketBuffer();
    private readonly object packetLock = new object();

    private UdpClient client;
    private Thread receiveThread;
    private volatile bool isRunning;
    private string allowedSenderIPAddress = "";
    private bool lockFirstSender;
    private string lockedSenderOnReceiveThread = "";

    public UdpReceiveTransport(UdpReceiveDiagnostics diagnostics)
    {
        this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
    }

    public bool IsRunning => isRunning;
    public bool HasSocket => client != null;

    public void Start(int port, string allowedSenderIP, bool lockSendersToFirst)
    {
        Stop();

        allowedSenderIPAddress = allowedSenderIP ?? "";
        lockFirstSender = lockSendersToFirst;
        lockedSenderOnReceiveThread = "";

        try
        {
            client = new UdpClient(port);
            isRunning = true;
            receiveThread = new Thread(ReceiveData)
            {
                IsBackground = true,
                Name = "iFacialMocap UDP Receiver"
            };
            receiveThread.Start();
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        isRunning = false;
        client?.Close();

        if (receiveThread != null &&
            receiveThread.IsAlive &&
            Thread.CurrentThread != receiveThread)
        {
            receiveThread.Join(1000);
        }

        receiveThread = null;
        client = null;

        lock (packetLock)
        {
            latestPacketBuffer.Clear();
        }
    }

    public bool TryTakeLatest(out UdpMocapPacketFrame frame)
    {
        lock (packetLock)
        {
            return latestPacketBuffer.TryTake(out frame);
        }
    }

    public void SendStreamingRequest(IPAddress iPhoneAddress, int port)
    {
        UdpClient activeClient = client ?? throw new InvalidOperationException("수신 소켓이 없습니다.");
        FacialMocapStreamingRequest.Send(activeClient, iPhoneAddress, port);
    }

    private void ReceiveData()
    {
        UdpClient activeClient = client;

        while (isRunning)
        {
            try
            {
                IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = activeClient.Receive(ref remoteEndPoint);
                diagnostics.NoteReceived();

                string senderIP = remoteEndPoint.Address.ToString();
                if (!IsAllowedSender(senderIP))
                {
                    diagnostics.NoteIgnored();
                    continue;
                }

                string text;
                try
                {
                    text = StrictUtf8.GetString(data);
                }
                catch (DecoderFallbackException)
                {
                    diagnostics.NoteInvalid();
                    continue;
                }

                if (!FacialMocapPacketValidator.IsValid(text))
                {
                    diagnostics.NoteInvalid();
                    continue;
                }

                if (!TryStoreLatestPacket(text, senderIP, DateTime.UtcNow))
                {
                    diagnostics.NoteIgnored();
                }
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException exception)
            {
                if (isRunning) diagnostics.QueueFatalError(UdpReceiveDiagnostics.FormatSocketError(exception));
                break;
            }
            catch (Exception exception)
            {
                if (isRunning) diagnostics.QueueFatalError($"수신 처리 중 오류가 발생했습니다: {exception.Message}");
                break;
            }
        }

        isRunning = false;
    }

    private bool IsAllowedSender(string senderIP)
    {
        if (string.IsNullOrEmpty(allowedSenderIPAddress) ||
            string.Equals(senderIP, allowedSenderIPAddress, StringComparison.Ordinal))
        {
            return true;
        }

        diagnostics.QueueSenderWarning(
            $"허용 IP {allowedSenderIPAddress}가 아닌 {senderIP}의 패킷을 무시했습니다.");
        return false;
    }

    private bool TryStoreLatestPacket(string text, string senderIP, DateTime receivedUtc)
    {
        lock (packetLock)
        {
            if (lockFirstSender)
            {
                if (string.IsNullOrEmpty(lockedSenderOnReceiveThread))
                {
                    lockedSenderOnReceiveThread = senderIP;
                }
                else if (!string.Equals(
                             lockedSenderOnReceiveThread,
                             senderIP,
                             StringComparison.Ordinal))
                {
                    diagnostics.QueueSenderWarning(
                        $"송신자가 {lockedSenderOnReceiveThread}에서 {senderIP}(으)로 변경되어 패킷을 무시했습니다.");
                    return false;
                }
            }

            var frame = new UdpMocapPacketFrame(
                text,
                senderIP,
                lockFirstSender ? lockedSenderOnReceiveThread : "잠금 사용 안 함",
                receivedUtc);
            if (latestPacketBuffer.Store(frame))
                diagnostics.NoteSuperseded();
            return true;
        }
    }
}
