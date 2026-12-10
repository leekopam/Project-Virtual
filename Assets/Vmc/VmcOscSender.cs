using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

// 아바타 적용(iFacialMocapAnimator) 뒤의 최종 자세를 보내야 하므로 더 늦게 실행한다.
[DefaultExecutionOrder(iFacialMocapAnimator.ExecutionOrder + 100)]
[RequireComponent(typeof(iFacialMocapAnimator))]
public sealed class VmcOscSender : MonoBehaviour
{
    private const float SendInterval = 1f / 30f;
    private const float RetryInterval = 1f;
    public const string TargetArgument = "-vmc-target"; // 예: -vmc-target 127.0.0.1:39539 (Warudo 기본 수신 포트)

    [Header("VMC OSC 송신 설정")]
    [Tooltip("활성화하면 현재 캐릭터의 최종 표정과 머리·눈 회전을 30 FPS로 송신합니다.")]
    public bool sendEnabled;

    [Tooltip("VMC 수신 프로그램이 실행 중인 PC의 IP")]
    public string targetIPAddress = "127.0.0.1";

    [Tooltip("VMC 수신 포트. 일반적인 Performer 수신 포트는 39540입니다.")]
    [Range(1, 65535)]
    public int targetPort = 39540;

    private readonly VmcOscPacketWriter packetWriter = new VmcOscPacketWriter();
    private readonly List<KeyValuePair<string, float>> appliedBlendShapes =
        new List<KeyValuePair<string, float>>(16);

    private iFacialMocapAnimator mocapAnimator;
    private UdpClient udpClient;
    private float nextSendAt;
    private float nextRetryAt;
    private string senderStatus = "중지됨";
    private DateTime? lastSentUtc;
    private int sentFrameCount;
    private int sendFailureCount;

    public string SenderStatus => senderStatus;
    public string LastSentAt => lastSentUtc.HasValue
        ? lastSentUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff")
        : "송신 기록 없음";
    public int SentFrameCount => sentFrameCount;
    public int SendFailureCount => sendFailureCount;
    public bool IsSending => sendEnabled && udpClient != null;

    private void Start()
    {
        mocapAnimator = GetComponent<iFacialMocapAnimator>();
        ApplyTargetArgument(Environment.GetCommandLineArgs());
        if (sendEnabled)
            StartSending();
    }

    private void LateUpdate()
    {
        if (!sendEnabled) return;

        if (udpClient == null)
        {
            if (Time.unscaledTime >= nextRetryAt)
                StartSending();
            return;
        }

        if (Time.unscaledTime < nextSendAt) return;

        nextSendAt = Time.unscaledTime + SendInterval;
        SendCurrentFrame();
    }

    private void OnDisable()
    {
        CloseSocket("중지됨");
    }

    private void OnDestroy()
    {
        CloseSocket("중지됨");
    }

    // 실행 인자로 대상이 오면 인스펙터 설정보다 우선해 송신을 켠다(빌드 실행 파일에서 Warudo 등으로 보낼 때).
    private void ApplyTargetArgument(string[] arguments)
    {
        int index = Array.IndexOf(arguments, TargetArgument);
        if (index < 0) return;

        string value = index + 1 < arguments.Length ? arguments[index + 1] : null;
        if (!TryParseTarget(value, out string address, out int port))
        {
            Debug.LogError($"[VMC] {TargetArgument} 값이 올바르지 않습니다(주소:포트): {value}");
            return;
        }

        targetIPAddress = address;
        targetPort = port;
        sendEnabled = true;
    }

    // "IP주소:포트" → 주소, 포트(1~65535). 송신이 IP만 받으므로 호스트 이름은 여기서 거른다.
    public static bool TryParseTarget(string value, out string address, out int port)
    {
        address = null;
        port = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;

        int separator = value.LastIndexOf(':');
        bool hasBothParts = separator > 0 && separator < value.Length - 1;
        if (!hasBothParts) return false;
        if (!int.TryParse(value.Substring(separator + 1), out port) || port < 1 || port > 65535) return false;

        string candidate = value.Substring(0, separator);
        if (!IPAddress.TryParse(candidate, out _)) return false;

        address = candidate;
        return true;
    }

    public void StartSending()
    {
        sendEnabled = true;
        CloseSocket(null);

        if (!IPAddress.TryParse(targetIPAddress, out IPAddress targetAddress))
        {
            senderStatus = "설정 오류: 대상 IP 확인 필요";
            nextRetryAt = Time.unscaledTime + RetryInterval;
            return;
        }

        if (targetPort < 1 || targetPort > 65535)
        {
            senderStatus = "설정 오류: 대상 포트 확인 필요";
            nextRetryAt = Time.unscaledTime + RetryInterval;
            return;
        }

        try
        {
            udpClient = new UdpClient();
            udpClient.Connect(targetAddress, targetPort);
            nextSendAt = Time.unscaledTime;
            senderStatus = "송신 중";
        }
        catch (Exception exception)
        {
            sendFailureCount++;
            senderStatus = $"송신 오류: {exception.Message}";
            nextRetryAt = Time.unscaledTime + RetryInterval;
            CloseSocket(senderStatus);
        }
    }

    public void StopSending()
    {
        sendEnabled = false;
        CloseSocket("중지됨");
    }

    public void RestartSending()
    {
        StopSending();
        StartSending();
    }

    public void ResetDiagnostics()
    {
        sentFrameCount = 0;
        sendFailureCount = 0;
        lastSentUtc = null;
    }

    private void SendCurrentFrame()
    {
        try
        {
            packetWriter.Reset();
            AddTrackedBone("Head", mocapAnimator.headBone);
            AddTrackedBone("LeftEye", mocapAnimator.leftEyeBone);
            AddTrackedBone("RightEye", mocapAnimator.rightEyeBone);

            mocapAnimator.CopyAppliedBlendShapes(appliedBlendShapes);
            foreach (KeyValuePair<string, float> blendShape in appliedBlendShapes)
            {
                if (VmcExpressionNameMapper.TryMap(blendShape.Key, out string expressionName))
                    packetWriter.AddBlend(expressionName, blendShape.Value);
            }

            packetWriter.AddBlendApply();
            ArraySegment<byte> packet = packetWriter.GetPacket();
            udpClient.Send(packet.Array, packet.Count);

            sentFrameCount++;
            lastSentUtc = DateTime.UtcNow;
            senderStatus = "송신 중";
        }
        catch (Exception exception)
        {
            sendFailureCount++;
            senderStatus = $"송신 오류: {exception.Message}";
            nextRetryAt = Time.unscaledTime + RetryInterval;
            CloseSocket(senderStatus);
        }
    }

    private void AddTrackedBone(string boneName, Transform bone)
    {
        if (bone != null)
            packetWriter.AddBone(boneName, bone.localPosition, bone.localRotation);
    }

    private void CloseSocket(string status)
    {
        if (udpClient != null)
        {
            udpClient.Close();
            udpClient = null;
        }

        if (!string.IsNullOrEmpty(status))
            senderStatus = status;
    }
}
