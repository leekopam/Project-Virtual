using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// 시연 영상·측정용 캡처: 실행 인자(DemoCaptureOptions)대로 재생 입력을 바꾸고, 주 카메라 화면과 적용값을 일정 간격으로 저장한다.
// 화면 없이(-batchmode) 실행해도 카메라를 직접 렌더하므로 사용자 화면을 쓰지 않는다. 인자가 없으면 아무 일도 하지 않는다.
// 저장이 요청 fps를 못 따라가면 프레임이 줄어든다. 실제 시각은 values.csv의 time_s에 있으므로 영상 편집은 그 시각을 기준으로 맞춘다.
[DefaultExecutionOrder(iFacialMocapAnimator.ExecutionOrder + 200)]
public sealed class DemoCaptureRecorder : MonoBehaviour
{
    public const string ValuesFileName = "values.csv";
    public const string SummaryFileName = "summary.txt";

    private const int FrameWidth = 1920;  // 시연 영상(1080p)에서 확대 없이 쓰도록 같은 크기로 저장
    private const int FrameHeight = 1080;
    // PNG 인코딩이 JPG보다 느려 전체 크기로는 초당 약 9장에 그친다. 영상에서 절반 폭 패널로만 쓰므로 절반 크기로 저장한다.
    private const int AlphaFrameDivisor = 2;
    private const int DepthBufferBits = 24;
    private const int JpgQuality = 90;
    private const int FailureExitCode = 1;
    private const string LiveRecordingPrefix = "live";
    private const string ValuesHeader = "time_s,frame,receiving,head_pitch,head_yaw,head_roll,jawOpen,eyeBlinkLeft,eyeBlinkRight";
    private static readonly string[] TrackedShapes = { "jawOpen", "eyeBlinkLeft", "eyeBlinkRight" };

    private DemoCaptureOptions options;
    private FacialMocapPacketReplayer replayer;
    private iFacialMocapAnimator animator;
    private FacialMocapHeadStepMeter stepMeter;
    private RenderTexture renderTarget;
    private Texture2D readback;
    private int frameWidth;
    private int frameHeight;
    private readonly StringBuilder values = new StringBuilder(ValuesHeader + "\n");
    private float startRealtime;
    private long startUnixMilliseconds;
    private float frameInterval;
    private float nextFrameRealtime;
    private int frameIndex;

    private void Awake()
    {
        try
        {
            options = DemoCaptureOptions.Parse(Environment.GetCommandLineArgs());
            if (!options.IsEnabled)
            {
                enabled = false;
                return;
            }

            Begin();
        }
        catch (Exception exception) when (exception is ArgumentException || FacialMocapRecordingFiles.IsFileAccessError(exception))
        {
            Fail($"시작 실패: {exception.Message}");
        }
    }

    private void Begin()
    {
        Directory.CreateDirectory(options.OutputFolder);
        Application.runInBackground = true;
        Application.targetFrameRate = Mathf.CeilToInt(options.Fps);
        replayer = FindObjectOfType<FacialMocapPacketReplayer>();
        if (options.UsesLiveInput) UseLiveInput();
        else ApplyReplayOptions();
        if (options.SendsSpout) EnableSpout();
        ApplyBackgroundWithoutController();
        stepMeter = gameObject.AddComponent<FacialMocapHeadStepMeter>();
        int divisor = options.SavesAlpha ? AlphaFrameDivisor : 1;
        frameWidth = FrameWidth / divisor;
        frameHeight = FrameHeight / divisor;
        renderTarget = new RenderTexture(frameWidth, frameHeight, DepthBufferBits);
        // 투명 저장은 카메라 배경의 알파(0)를 그대로 남기도록 RGBA로 읽는다.
        readback = new Texture2D(frameWidth, frameHeight, options.SavesAlpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        startRealtime = Time.realtimeSinceStartup;
        startUnixMilliseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        frameInterval = 1f / options.Fps;
        nextFrameRealtime = startRealtime;
        Debug.Log($"[DemoCapture] 시작: {options.OutputFolder}, {options.Seconds}초, {options.Fps}fps");
    }

    // 녹화 재생기 대신 빌드에서 꺼 둔 실시간 수신기를 켜 표정 공급원으로 바꾸고, 받은 원본 패킷도 기록한다.
    // 애니메이터가 Start에서 공급원을 구독하므로 그보다 앞선 Awake에서 바꾼다.
    private void UseLiveInput()
    {
        var receiver = FindObjectOfType<UDPReceiver>(true);
        var target = FindObjectOfType<iFacialMocapAnimator>();
        if (receiver == null || target == null)
            throw new ArgumentException("씬에 UDPReceiver 또는 iFacialMocapAnimator가 없어 실시간 입력을 쓸 수 없습니다.");

        if (replayer != null) replayer.enabled = false;
        replayer = null;
        receiver.enabled = true;
        target.packetSource = receiver;

        var packetRecorder = gameObject.AddComponent<FacialMocapPacketRecorder>();
        packetRecorder.receiver = receiver;
        packetRecorder.fileNamePrefix = LiveRecordingPrefix;
        packetRecorder.recordOnStart = true;
        Debug.Log($"[DemoCapture] 실시간 입력 사용: 포트 {receiver.port}, iPhone {receiver.iPhoneIPAddress}");
    }

    // 방송 컨트롤러가 없는 씬(네트워크 확인 빌드)에서도 -broadcast-background를 적용한다.
    // 원격 PC만 배경을 바꿔 찍으면 두 화면이 서로 다른 실행본이라는 것이 드러난다.
    private static void ApplyBackgroundWithoutController()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        bool isRequested = Array.IndexOf(arguments, BroadcastController.BackgroundArgument) >= 0;
        if (!isRequested || FindObjectOfType<BroadcastController>() != null) return;

        var mode = BroadcastController.ReadBackgroundArgument(arguments, BroadcastController.BackgroundMode.Skybox);
        BroadcastController.ApplyBackground(Camera.main, mode, BroadcastController.DefaultBackgroundColor);
        Debug.Log($"[DemoCapture] 배경 {mode} 적용");
    }

    // OBS 시연 녹화용: 빌드에서 꺼 둔 Spout 송출을 켠다.
    private static void EnableSpout()
    {
        var sender = FindObjectOfType<Klak.Spout.SpoutSender>(true);
        if (sender == null)
        {
            Debug.LogWarning("[DemoCapture] Spout 송출기가 씬에 없어 -capture-spout를 적용하지 못했습니다.");
            return;
        }

        sender.enabled = true;
        if (!sender.gameObject.activeInHierarchy)
        {
            Debug.LogWarning("[DemoCapture] Spout 송출기 오브젝트가 꺼져 있어 송출되지 않습니다.");
            return;
        }
        Debug.Log("[DemoCapture] Spout 송출 켬");
    }

    // 재생기의 Start(재생 시작)보다 먼저 바꿔야 하므로 Awake에서 적용한다.
    private void ApplyReplayOptions()
    {
        if (replayer == null)
        {
            Debug.LogWarning("[DemoCapture] 재생기가 없어 녹화·반복·손실 인자를 무시합니다.");
            return;
        }

        if (options.RecordingFileName != null) replayer.recordingFileName = options.RecordingFileName;
        if (options.Loop.HasValue) replayer.loop = options.Loop.Value;
        if (options.LossPercent.HasValue) replayer.simulatedLossPercent = options.LossPercent.Value;
    }

    private void LateUpdate()
    {
        // 네트워크 확인 빌드에서는 아바타가 접속 뒤에 생기므로 잃으면 다시 찾는다.
        if (animator == null) AttachAnimator();

        float now = Time.realtimeSinceStartup;
        if (now - startRealtime >= options.Seconds)
        {
            Finish();
            return;
        }

        if (now < nextFrameRealtime) return;

        // 일정한 간격을 유지하되, 한 간격 넘게 밀리면 따라잡지 않고 현재 시각부터 다시 센다.
        nextFrameRealtime += frameInterval;
        if (nextFrameRealtime < now) nextFrameRealtime = now + frameInterval;

        if (!TrySaveFrame()) return;

        AppendValues(now - startRealtime);
        frameIndex++;
    }

    // 장면에 아바타가 여럿이면 처음 찾은 것을 쓴다(캡처 빌드와 네트워크 확인 빌드는 화면당 하나).
    private void AttachAnimator()
    {
        animator = FindObjectOfType<iFacialMocapAnimator>();
        if (animator == null) return;

        stepMeter.head = animator.headBone;
        stepMeter.ResetMeasurement();
        if (options.FilterEnabled.HasValue) animator.smoothing.enableFilter = options.FilterEnabled.Value;
    }

    // 카메라가 없으면 저장하지 않는다. 파일 번호에 빈칸이 생기지 않도록 실패 시 번호를 올리지 않는다.
    private bool TrySaveFrame()
    {
        Camera camera = Camera.main;
        if (camera == null) return false;

        RenderTexture previousTarget = camera.targetTexture;
        camera.targetTexture = renderTarget;
        camera.Render();
        camera.targetTexture = previousTarget;

        RenderTexture previousActive = RenderTexture.active;
        RenderTexture.active = renderTarget;
        readback.ReadPixels(new Rect(0, 0, frameWidth, frameHeight), 0, 0);
        readback.Apply();
        RenderTexture.active = previousActive;

        try
        {
            string file = Path.Combine(options.OutputFolder, $"{frameIndex:D5}.{(options.SavesAlpha ? "png" : "jpg")}");
            File.WriteAllBytes(file, options.SavesAlpha ? readback.EncodeToPNG() : readback.EncodeToJPG(JpgQuality));
            return true;
        }
        catch (Exception exception) when (FacialMocapRecordingFiles.IsFileAccessError(exception))
        {
            Fail($"프레임 저장 실패: {exception.Message}");
            return false;
        }
    }

    private void AppendValues(float elapsed)
    {
        Vector3 head = animator != null && animator.headBone != null ? animator.headBone.localEulerAngles : Vector3.zero;
        values.Append(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2},{3:F2},{4:F2},{5:F2}",
            elapsed, frameIndex, ReceivingState(), SignedAngle(head.x), SignedAngle(head.y), SignedAngle(head.z)));
        foreach (string shape in TrackedShapes)
            values.Append(string.Format(CultureInfo.InvariantCulture, ",{0:F1}", ShapeWeight(shape)));
        values.Append('\n');
    }

    // 1: 수신 중, 0: 끊김, -1: 공급원 없음(원격 시청 화면)
    private int ReceivingState()
    {
        var source = animator != null ? animator.packetSource as IFacialMocapPacketSource : null;
        if (source == null) return -1;
        return source.IsReceivingPackets ? 1 : 0;
    }

    // 메시에 없는 표정은 -1로 남긴다.
    private float ShapeWeight(string shapeName)
    {
        SkinnedMeshRenderer face = animator != null ? animator.faceMeshRenderer : null;
        int index = face != null && face.sharedMesh != null ? face.sharedMesh.GetBlendShapeIndex(shapeName) : -1;
        return index < 0 ? -1f : face.GetBlendShapeWeight(index);
    }

    private static float SignedAngle(float degrees) => degrees > 180f ? degrees - 360f : degrees;

    // start_unix_ms: 여러 실행본(호스트·클라이언트) 화면을 같은 시계로 맞출 때 쓰는 캡처 시작 시각.
    // 다른 장치(-smoke-loss 등)가 재생기 값을 바꿀 수 있으므로 요약에는 인자가 아니라 실제 적용값을 적는다.
    private string BuildSummary()
    {
        string filter = animator != null ? animator.smoothing.enableFilter.ToString() : "unknown";
        string loss = replayer != null ? replayer.simulatedLossPercent.ToString(CultureInfo.InvariantCulture) : "none";
        string loop = replayer != null ? replayer.loop.ToString() : "none";
        string recording = replayer != null ? replayer.recordingFileName : "none";
        return string.Format(CultureInfo.InvariantCulture,
            "frames={0}\nseconds={1:F1}\nmax_head_step_deg={2:F3}\nhead_step_samples={3}\nfilter={4}\nloss_percent={5}\nloop={6}\nrecording={7}\nstart_unix_ms={8}\n",
            frameIndex, options.Seconds, stepMeter.MaxStepDegrees, stepMeter.SampleCount, filter, loss, loop, recording, startUnixMilliseconds);
    }

    private void Finish()
    {
        enabled = false;
        try
        {
            File.WriteAllText(Path.Combine(options.OutputFolder, ValuesFileName), values.ToString());
            File.WriteAllText(Path.Combine(options.OutputFolder, SummaryFileName), BuildSummary());
            Debug.Log($"[DemoCapture] 종료: {frameIndex}프레임 저장");
            Application.Quit();
        }
        catch (Exception exception) when (FacialMocapRecordingFiles.IsFileAccessError(exception))
        {
            Fail($"결과 저장 실패: {exception.Message}");
        }
    }

    // 배치 실행이 멈춘 채 남지 않도록 오류를 남기고 실패 코드로 종료한다.
    private void Fail(string message)
    {
        Debug.LogError($"[DemoCapture] {message}");
        enabled = false;
        Application.Quit(FailureExitCode);
    }

    private void OnDestroy()
    {
        if (renderTarget != null) Destroy(renderTarget);
        if (readback != null) Destroy(readback);
    }
}
