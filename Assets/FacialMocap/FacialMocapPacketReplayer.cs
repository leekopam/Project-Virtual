using System;
using System.IO;
using UnityEngine;

// 녹화 파일을 원래 시간 간격대로 재생해 실시간 수신과 같은 적용 파이프라인에 넣는다.
public sealed class FacialMocapPacketReplayer : MonoBehaviour, IFacialMocapPacketSource
{
    [Tooltip("Recordings 폴더 안의 재생할 파일 이름")]
    public string recordingFileName = "sample.txt";

    [Tooltip("끝까지 재생하면 처음부터 다시 재생합니다.")]
    public bool loop = true;

    [Tooltip("Play 시작과 동시에 재생합니다.")]
    public bool playOnStart = true;

    [Tooltip("이 시간 동안 패킷이 없으면 신호 끊김으로 처리합니다. UDPReceiver와 같은 값을 쓰면 녹화 속 끊김도 실시간과 똑같이 재현됩니다.")]
    [Min(0.1f)]
    public float signalTimeout = 1.0f;

    [Tooltip("손실 내성 비교용으로 버릴 패킷 비율(%). 같은 시드로 버리므로 0%와 10% 결과를 같은 조건에서 비교할 수 있습니다.")]
    [Range(0f, FacialMocapLossSimulator.MaxLossPercent)]
    public float simulatedLossPercent = 0f;

    private const int LossSimulationSeed = 1234;
    private const float LossWindowSeconds = 10f;
    private const double PercentScale = 100d;

    private readonly FacialMocapLossSimulator lossSimulator = new FacialMocapLossSimulator(LossSimulationSeed);
    private FacialMocapRecordingTimeline timeline;
    private float playStartRealtime;
    private float lastPacketRealtime = float.NegativeInfinity;
    private readonly FacialMocapRollingWindow duePackets = new FacialMocapRollingWindow(LossWindowSeconds);
    private readonly FacialMocapRollingWindow droppedPackets = new FacialMocapRollingWindow(LossWindowSeconds);

    public event Action<string> OnDataReceived;

    // 최근 10초 동안 실제로 버린 패킷 비율(%). 화면 표시용
    public double ObservedLossPercent
    {
        get
        {
            float now = Time.realtimeSinceStartup;
            double due = duePackets.Sum(now);
            return due > 0d ? droppedPackets.Sum(now) / due * PercentScale : 0d;
        }
    }

    // 실시간 수신과 같은 규칙: 마지막 패킷 이후 signalTimeout이 지나면 끊김으로 본다.
    public bool IsReceivingPackets
    {
        get
        {
            bool isPlaying = isActiveAndEnabled && timeline != null;
            bool hasRecentPacket = Time.realtimeSinceStartup - lastPacketRealtime <= signalTimeout;
            return isPlaying && hasRecentPacket;
        }
    }

    private void Start()
    {
        if (playOnStart)
            Play();
    }

    private void Update()
    {
        if (timeline == null) return;

        long elapsedMilliseconds = (long)((Time.realtimeSinceStartup - playStartRealtime) * 1000f);
        bool hasDuePacket = timeline.TryAdvance(elapsedMilliseconds, out string packet);
        if (hasDuePacket)
            Deliver(packet);

        if (timeline.IsFinished && loop)
            Rewind();
    }

    private void Deliver(string packet)
    {
        float now = Time.realtimeSinceStartup;
        duePackets.Add(now, 1d);
        if (lossSimulator.ShouldDrop(simulatedLossPercent))
        {
            droppedPackets.Add(now, 1d);
            return;
        }

        lastPacketRealtime = now;
        OnDataReceived?.Invoke(packet);
    }

    [ContextMenu("재생")]
    public void Play()
    {
        string path = null;
        try
        {
            path = FacialMocapRecordingFiles.ResolvePath(recordingFileName);
            timeline = FacialMocapRecordingTimeline.Parse(File.ReadLines(path));
        }
        catch (Exception exception) when (FacialMocapRecordingFiles.IsFileAccessError(exception))
        {
            timeline = null;
            Debug.LogError($"[Replay] 녹화 파일을 읽을 수 없습니다: {exception.Message} " +
                           "FacialMocapPacketRecorder로 녹화한 뒤 Recordings 폴더의 파일 이름을 지정하세요.");
            return;
        }

        if (timeline.PacketCount == 0)
        {
            Debug.LogError($"[Replay] 재생할 패킷이 없습니다: {path}");
            timeline = null;
            return;
        }

        if (timeline.SkippedLineCount > 0)
            Debug.LogWarning($"[Replay] 형식이 맞지 않는 {timeline.SkippedLineCount}줄을 건너뛰었습니다.");

        Rewind();
        Debug.Log($"[Replay] 재생 시작: {timeline.PacketCount}개 패킷, {path}");
    }

    [ContextMenu("정지")]
    public void Stop()
    {
        timeline = null;
    }

    private void Rewind()
    {
        timeline.Rewind();
        lossSimulator.Restart();
        playStartRealtime = Time.realtimeSinceStartup;
    }
}
