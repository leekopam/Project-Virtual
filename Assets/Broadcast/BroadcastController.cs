using System;
using UnityEngine;

// 혼자 방송할 때의 실행 설정(백그라운드 갱신·fps 상한·배경·조명)과 표정·카메라 핫키를 맡는다.
// 표정은 애니메이터의 표정 층으로 넣으므로 필터·네트워크 송신 값에도 그대로 들어간다.
public sealed class BroadcastController : MonoBehaviour
{
    public enum BackgroundMode
    {
        Skybox,
        SolidColor,
        Transparent, // Spout로 OBS에 아바타만 합성할 때(알파 0). 창 자체는 투명해지지 않는다
    }

    // 실행 인자로 배경을 정한다(예: -broadcast-background transparent). 없으면 씬 설정을 쓴다.
    public const string BackgroundArgument = "-broadcast-background";

    private const string HotkeyLayerName = FacialMocapExpressionLayers.HotkeyLayer;
    private const float FpsSmoothing = 0.1f;
    private const int StatsFontSize = 18;
    private static readonly Rect StatsRect = new Rect(10, 10, 900, 30);
    private const float FpsLogAfterSeconds = 5f; // 시작 직후 로딩 구간을 지난 뒤 한 번 기록한다

    [Header("실행")]
    [Tooltip("다른 창이 앞에 있어도 계속 갱신합니다.")]
    public bool runInBackground = true;
    [Tooltip("fps 상한. 0 이하이면 제한하지 않습니다.")]
    public int targetFrameRate = 60;

    [Header("배경·조명")]
    public BackgroundMode background = BackgroundMode.Skybox;
    public static readonly Color DefaultBackgroundColor = new Color(0.19f, 0.3f, 0.47f, 1f);
    public Color backgroundColor = DefaultBackgroundColor;
    public Light keyLight;
    public Color lightColor = new Color(1f, 0.957f, 0.839f, 1f);
    [Range(0f, 3f)] public float lightIntensity = 1f;

    [Header("핫키")]
    public iFacialMocapAnimator animator;
    public FacialMocapCameraRig cameraRig;
    public AvatarInteractionPlayer interactionPlayer;
    [Tooltip("표정이 켜지고 꺼지는 시간(초)")]
    [Min(0.01f)] public float expressionFadeSeconds = 0.15f;

    [Header("화면 통계")]
    [Tooltip("Spout 송출 화면에도 함께 나가므로 기본은 꺼 둔다(F12로 전환)")]
    public bool showStats;

    private int activeExpression = BroadcastHotkeys.NoExpression; // 핫키로 고른 표정
    private int shownExpression = BroadcastHotkeys.NoExpression;  // 표정 층에 실려 있는 표정(바꿀 때는 꺼진 뒤 교체)
    private int originalVSyncCount;
    private float smoothedFps;
    private GUIStyle statsStyle;
    private bool hasLoggedFps;

    public int ActiveExpression => activeExpression;

    private void Awake()
    {
        originalVSyncCount = QualitySettings.vSyncCount;
        background = ReadBackgroundArgument(Environment.GetCommandLineArgs(), background);
        ApplyRuntimeSettings();
        if (cameraRig != null && cameraRig.CurrentIndex < 0) cameraRig.Select(0); // 통계에 실제 카메라 번호가 나오게 한다
    }

    private void OnValidate()
    {
        if (Application.isPlaying) ApplyRuntimeSettings();
    }

    private void Update()
    {
        foreach (KeyCode key in BroadcastHotkeys.Keys)
        {
            if (Input.GetKeyDown(key)) Handle(BroadcastHotkeys.Resolve(key));
        }

        FadeExpression();
        float fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
        smoothedFps = smoothedFps <= 0f ? fps : Mathf.Lerp(smoothedFps, fps, FpsSmoothing);
        LogFpsOnce();
    }

    // 값이 없거나 잘못되면 경고를 남기고 기존 배경을 유지한다(방송 시작을 막지 않는다).
    public static BackgroundMode ReadBackgroundArgument(string[] arguments, BackgroundMode fallback)
    {
        int index = Array.IndexOf(arguments, BackgroundArgument);
        if (index < 0) return fallback;

        bool hasValue = index + 1 < arguments.Length;
        bool isName = hasValue && !int.TryParse(arguments[index + 1], out _); // 숫자 값("2")은 이름이 아니므로 거부
        if (isName && Enum.TryParse(arguments[index + 1], true, out BackgroundMode mode) && Enum.IsDefined(typeof(BackgroundMode), mode))
            return mode;

        Debug.LogWarning($"{BackgroundArgument} 값은 skybox, solidcolor, transparent 중 하나여야 합니다. 씬 설정({fallback})을 유지합니다.");
        return fallback;
    }

    public void ApplyRuntimeSettings()
    {
        Application.runInBackground = runInBackground;
        Application.targetFrameRate = targetFrameRate > 0 ? targetFrameRate : -1;
        // vSync가 켜져 있으면 targetFrameRate가 무시되므로 상한을 쓸 때만 끄고, 상한을 풀면 원래 값으로 돌린다.
        QualitySettings.vSyncCount = targetFrameRate > 0 ? 0 : originalVSyncCount;

        ApplyBackground(Camera.main, background, backgroundColor);
        if (keyLight != null)
        {
            keyLight.color = lightColor;
            keyLight.intensity = lightIntensity;
        }
    }

    public void Handle(BroadcastHotkey hotkey)
    {
        if (hotkey.Kind == BroadcastHotkeyKind.Camera)
        {
            if (cameraRig != null) cameraRig.Select(hotkey.Index);
            return;
        }

        if (hotkey.Kind == BroadcastHotkeyKind.ToggleStats)
        {
            showStats = !showStats;
            return;
        }

        if (hotkey.Kind == BroadcastHotkeyKind.Interaction)
        {
            if (interactionPlayer != null) interactionPlayer.Play((AvatarInteractionKind)hotkey.Index);
            return;
        }

        int next = BroadcastHotkeys.NextExpression(activeExpression, hotkey);
        if (next == activeExpression || animator == null) return;

        activeExpression = next;
    }

    private void FadeExpression()
    {
        if (animator == null) return;

        // 다른 표정으로 바꿀 때는 지금 표정을 먼저 끄고(페이드 아웃) 다 꺼진 뒤 새 표정으로 교체해 페이드 인한다.
        FacialMocapExpressionLayers layers = animator.ExpressionLayers;
        float blend = layers.BlendOf(HotkeyLayerName);
        bool needsSwap = shownExpression != activeExpression;
        if (needsSwap && blend <= 0f)
        {
            shownExpression = activeExpression;
            if (shownExpression != BroadcastHotkeys.NoExpression)
                layers.Set(HotkeyLayerName, BroadcastExpressionPresets.All[shownExpression].Weights, 0f);
            needsSwap = false;
        }

        float target = needsSwap || shownExpression == BroadcastHotkeys.NoExpression ? 0f : 1f;
        layers.SetBlend(HotkeyLayerName, Mathf.MoveTowards(blend, target, Time.deltaTime / expressionFadeSeconds));
    }

    // 창이 없는 실행(배치·원격)에서도 fps 상한이 지켜지는지 로그로 확인할 수 있게 한다.
    private void LogFpsOnce()
    {
        if (hasLoggedFps || Time.realtimeSinceStartup < FpsLogAfterSeconds) return;

        hasLoggedFps = true;
        Debug.Log($"[Broadcast] 측정 fps {smoothedFps:0.0} / 상한 {targetFrameRate} / 백그라운드 갱신 {Application.runInBackground}");
    }

    // 방송 컨트롤러가 없는 씬(네트워크 확인 빌드)도 같은 규칙으로 배경을 바꿀 수 있게 공개한다.
    public static void ApplyBackground(Camera targetCamera, BackgroundMode background, Color backgroundColor)
    {
        if (targetCamera == null) return;

        switch (background)
        {
            case BackgroundMode.Skybox:
                targetCamera.clearFlags = CameraClearFlags.Skybox;
                break;
            case BackgroundMode.SolidColor:
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = backgroundColor;
                break;
            case BackgroundMode.Transparent:
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                break;
        }
    }

    private void OnGUI()
    {
        if (!showStats) return;

        statsStyle ??= new GUIStyle(GUI.skin.label) { fontSize = StatsFontSize };
        string cap = targetFrameRate > 0 ? targetFrameRate.ToString() : "없음";
        string expression = activeExpression == BroadcastHotkeys.NoExpression
            ? "기본"
            : BroadcastExpressionPresets.All[activeExpression].Label;
        int cameraNumber = cameraRig != null ? cameraRig.CurrentIndex + 1 : 0;
        GUI.Label(StatsRect,
            $"fps {smoothedFps:0} / 상한 {cap} · 표정 {expression}(F1~F4) · 카메라 {cameraNumber}(1~3) · 던지기 T · 쓰다듬기 Y · 통계 F12", statsStyle);
    }
}
