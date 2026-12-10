using System;
using System.IO;
using UnityEngine;

// UDP로 받은 원본 패킷을 수신 경과 시각과 함께 Recordings 폴더에 기록한다.
public sealed class FacialMocapPacketRecorder : MonoBehaviour
{
    [Tooltip("녹화할 원본 패킷을 받는 UDPReceiver")]
    public UDPReceiver receiver;

    [Tooltip("Play 시작과 동시에 녹화합니다.")]
    public bool recordOnStart;

    [Tooltip("녹화 파일 이름 앞부분. 뒤에 시작 시각이 붙습니다.")]
    public string fileNamePrefix = "recording";

    [Tooltip("이 시간(초)이 지나면 자동으로 녹화를 멈춥니다. 0이면 직접 멈출 때까지 녹화합니다. 커밋용 샘플은 30초")]
    [Min(0f)]
    public float autoStopSeconds = 0f;

    private StreamWriter writer;
    private float recordingStartRealtime;

    public bool IsRecording => writer != null;
    public string CurrentFilePath { get; private set; } = "";
    public int RecordedPacketCount { get; private set; }

    private void Start()
    {
        if (recordOnStart)
            StartRecording();
    }

    private void Update()
    {
        bool isAutoStopDue = IsRecording && autoStopSeconds > 0f &&
                             Time.realtimeSinceStartup - recordingStartRealtime >= autoStopSeconds;
        if (isAutoStopDue)
            StopRecording();
    }

    private void OnDisable()
    {
        StopRecording();
    }

    [ContextMenu("녹화 시작")]
    public void StartRecording()
    {
        if (IsRecording) return;

        if (receiver == null)
        {
            Debug.LogError("[Recording] UDPReceiver가 지정되지 않아 녹화를 시작할 수 없습니다.");
            return;
        }

        string fileName = $"{fileNamePrefix}-{DateTime.Now:yyyyMMdd-HHmmss}.txt";
        string path;
        try
        {
            path = FacialMocapRecordingFiles.ResolvePath(fileName);
            Directory.CreateDirectory(FacialMocapRecordingFiles.Folder);
            writer = new StreamWriter(path, false);
        }
        catch (Exception exception) when (FacialMocapRecordingFiles.IsFileAccessError(exception))
        {
            Debug.LogError($"[Recording] 녹화 파일을 만들 수 없습니다: {exception.Message}");
            return;
        }

        CurrentFilePath = path;
        RecordedPacketCount = 0;
        recordingStartRealtime = Time.realtimeSinceStartup;
        receiver.OnDataReceived += RecordPacket;
        Debug.Log($"[Recording] 녹화 시작: {path}");
    }

    [ContextMenu("녹화 중지")]
    public void StopRecording()
    {
        if (!IsRecording) return;

        if (receiver != null)
            receiver.OnDataReceived -= RecordPacket;

        writer.Dispose();
        writer = null;
        Debug.Log($"[Recording] 녹화 종료: {RecordedPacketCount}개 패킷, {CurrentFilePath}");
    }

    // ponytail: 수신 버퍼가 프레임당 최신 패킷만 넘기므로 같은 프레임에 밀린 패킷은 녹화되지 않는다.
    // 원본 전체가 필요해지면 UdpReceiveTransport 단계에서 기록하도록 옮긴다.
    private void RecordPacket(string packet)
    {
        long elapsedMilliseconds = (long)((Time.realtimeSinceStartup - recordingStartRealtime) * 1000f);
        if (!FacialMocapRecordingFormat.TryFormatLine(elapsedMilliseconds, packet, out string line)) return;

        try
        {
            writer.WriteLine(line);
            RecordedPacketCount++;
        }
        catch (IOException exception)
        {
            Debug.LogError($"[Recording] 기록 중 오류로 녹화를 멈춥니다: {exception.Message}");
            StopRecording();
        }
    }
}
