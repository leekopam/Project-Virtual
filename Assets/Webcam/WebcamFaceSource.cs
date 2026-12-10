#if PROJECT_VIRTUAL_MEDIAPIPE
using System;
using System.Collections.Generic;
using System.Text;
using Mediapipe.Tasks.Vision.FaceLandmarker;
using Mediapipe.Unity.Experimental;
using UnityEngine;

// 웹캠 → MediaPipe FaceLandmarker → iFacialMocap 형식 패킷. iPhone 수신기 대신 표정 공급원으로 꽂는다.
// 같은 패킷 문자열을 내므로 필터·녹화·네트워크 송신·표정 매핑은 그대로 쓴다.
public sealed class WebcamFaceSource : MonoBehaviour, IFacialMocapPacketSource
{
    private const int RequestedWidth = 640;
    private const int RequestedHeight = 480;
    private const int RequestedFps = 30;
    private const int MinReadyWidth = 16; // 장치가 실제 영상을 내기 전에는 폭이 16 이하로 나온다
    private const double MillisecondsPerSecond = 1000.0;

    [Tooltip("face_landmarker_v2_with_blendshapes.bytes")]
    public TextAsset model;
    [Tooltip("비우면 첫 번째 웹캠")]
    public string deviceName = "";
    [Tooltip("얼굴을 놓친 뒤 끊김으로 볼 시간(초)")]
    public float signalTimeout = 1.0f;

    public event Action<string> OnDataReceived;

    public bool IsReceivingPackets => lastPacketRealtime >= 0f && Time.realtimeSinceStartup - lastPacketRealtime <= signalTimeout;
    public string LastError { get; private set; }
    public int FramesProcessed { get; private set; } // 카메라 프레임을 분석한 횟수(0이면 카메라 영상이 안 들어온다)
    public int FacesFound { get; private set; }      // 얼굴을 찾은 횟수(프레임은 있는데 0이면 얼굴이 화면에 없다)

    private WebCamTexture webcam;
    private TextureFrame frame;
    private FaceLandmarker landmarker;
    private FaceLandmarkerResult result;
    private readonly Dictionary<string, float> scores = new Dictionary<string, float>();
    private readonly StringBuilder packet = new StringBuilder(2048);
    private float lastPacketRealtime = -1f;
    private long lastTimestampMs = -1;

    private void OnEnable()
    {
        if (model == null) { Fail("모델 파일이 연결되지 않았습니다"); return; }
        if (WebCamTexture.devices.Length == 0) { Fail("웹캠을 찾지 못했습니다"); return; }

        var options = new FaceLandmarkerOptions(
            new Mediapipe.Tasks.Core.BaseOptions(Mediapipe.Tasks.Core.BaseOptions.Delegate.CPU, modelAssetBuffer: model.bytes),
            Mediapipe.Tasks.Vision.Core.RunningMode.VIDEO,
            numFaces: 1,
            outputFaceBlendshapes: true,
            outputFaceTransformationMatrixes: true);
        try
        {
            landmarker = FaceLandmarker.CreateFromOptions(options);
        }
        catch (Exception exception)
        {
            // 모델 손상·네이티브 DLL 누락. 카메라를 켜기 전에 실패시켜 장치를 점유하지 않는다.
            Fail($"얼굴 분석기를 만들지 못했습니다: {exception.Message}");
            return;
        }

        result = FaceLandmarkerResult.Alloc(1, outputFaceBlendshapes: true, outputFaceTransformationMatrixes: true);
        string device = string.IsNullOrEmpty(deviceName) ? WebCamTexture.devices[0].name : deviceName;
        webcam = new WebCamTexture(device, RequestedWidth, RequestedHeight, RequestedFps);
        webcam.Play();
        Debug.Log($"[Webcam] 얼굴 추적 시작: {device}");
    }

    private void OnDisable()
    {
        // Close만으로는 작업 핸들이 해제되지 않아 Dispose로 닫는다(Dispose가 Close를 포함).
        ((IDisposable)landmarker)?.Dispose();
        landmarker = null;
        frame?.Dispose();
        frame = null;
        if (webcam != null) { webcam.Stop(); Destroy(webcam); webcam = null; }
    }

    private void Update()
    {
        bool hasNewFrame = landmarker != null && webcam != null && webcam.width > MinReadyWidth && webcam.didUpdateThisFrame;
        if (!hasNewFrame) return;

        if (frame == null || frame.width != webcam.width || frame.height != webcam.height)
        {
            frame?.Dispose();
            frame = new TextureFrame(webcam.width, webcam.height);
        }

        // WebCamTexture는 아래에서 위로 쌓이므로 MediaPipe가 기대하는 위→아래 순서로 뒤집는다. 좌우 반전은 하지 않는다.
        frame.ReadTextureOnCPU(webcam, flipHorizontally: false, flipVertically: true);
        long timestampMs = Math.Max(lastTimestampMs + 1, (long)(Time.realtimeSinceStartupAsDouble * MillisecondsPerSecond));
        lastTimestampMs = timestampMs;

        using var image = frame.BuildCPUImage();
        FramesProcessed++;
        if (!landmarker.TryDetectForVideo(image, timestampMs, null, ref result)) return;
        if (!TryReadFace(out Vector3 headEuler)) return;

        FacesFound++;
        lastPacketRealtime = Time.realtimeSinceStartup;
        OnDataReceived?.Invoke(WebcamFacePacket.Build(scores, headEuler, packet));
    }

    private bool TryReadFace(out Vector3 headEuler)
    {
        headEuler = Vector3.zero;
        bool hasFace = result.faceBlendshapes != null && result.faceBlendshapes.Count > 0
            && result.facialTransformationMatrixes != null && result.facialTransformationMatrixes.Count > 0;
        if (!hasFace) return false;

        scores.Clear();
        foreach (var category in result.faceBlendshapes[0].categories) scores[category.categoryName] = category.score;
        headEuler = WebcamFacePacket.HeadEulerFromPluginMatrix(result.facialTransformationMatrixes[0]);
        return true;
    }

    private void Fail(string message)
    {
        LastError = message;
        Debug.LogWarning($"[Webcam] {message}");
        enabled = false;
    }
}
#endif
