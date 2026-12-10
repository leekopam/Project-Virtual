// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

// Fusion Host 세션을 시작하고, 호스트는 아바타를 생성해 자기 표정 공급원(UDPReceiver 또는 재생기)에 연결한다.
// 실행 인자 "-fusion-mode client"로 같은 빌드를 시청 클라이언트로 띄우고,
// "-mocap-source live|webcam"으로 호스트 입력을 녹화 재생 대신 iPhone 실시간 수신·웹캠 얼굴 추적으로 바꿀 수 있다.
public sealed class FacialMocapNetworkSession : MonoBehaviour
{
    private const string ModeArgument = "-fusion-mode";
    private const string ClientModeValue = "client";
    private const int ClientJoinAttempts = 5;
    private const int ClientRetryDelayMilliseconds = 3000;

    [Tooltip("FacialMocapNetworkAvatar와 iFacialMocapAnimator가 붙은 네트워크 아바타 프리팹")]
    public NetworkObject avatarPrefab;

    [Tooltip("호스트 아바타가 받을 표정 공급원(UDPReceiver 또는 FacialMocapPacketReplayer)")]
    public MonoBehaviour hostPacketSource;

    [Tooltip("\"-mocap-source live\" 인자로 고르는 실시간 수신기(UDPReceiver). 포트 충돌을 막기 위해 꺼진 객체에 두면 고를 때 켠다.")]
    public MonoBehaviour livePacketSource;

    [Tooltip("\"-mocap-source webcam\" 인자로 고르는 웹캠 얼굴 추적(WebcamFaceSource). 꺼진 객체에 두면 고를 때 켠다.")]
    public MonoBehaviour webcamPacketSource;

    [Tooltip("실행 인자가 없을 때의 시작 방식")]
    public GameMode defaultMode = GameMode.Host;

    [Tooltip("같은 이름의 세션에 호스트와 시청 클라이언트가 모인다.")]
    public string sessionName = "project-virtual";

    public NetworkRunner Runner { get; private set; }

    private async void Start()
    {
        GameMode mode = ResolveMode(Environment.GetCommandLineArgs(), defaultMode);
        for (int attempt = 1; ; attempt++)
        {
            StartGameResult result = await StartRunner(mode);
            if (this == null) return;
            if (result.Ok) break;

            // 클라이언트가 호스트보다 먼저 켜지면 방이 아직 없다. 잠시 뒤 다시 들어간다.
            bool canRetry = mode == GameMode.Client && result.ShutdownReason == ShutdownReason.GameNotFound &&
                            attempt < ClientJoinAttempts;
            if (!canRetry)
            {
                Debug.LogError($"[NetworkSession] 세션 시작 실패: {result.ShutdownReason} {result.ErrorMessage}");
                return;
            }

            Debug.LogWarning($"[NetworkSession] 호스트 세션이 아직 없어 다시 접속합니다({attempt}/{ClientJoinAttempts}).");
            await Task.Delay(ClientRetryDelayMilliseconds);
            if (this == null) return;
        }

        Debug.Log($"[NetworkSession] 세션 시작: {mode}, 세션 '{sessionName}'");
        if (Runner.IsServer)
        {
            UseLiveSourceIfRequested();
            SpawnHostAvatar();
        }
    }

    // Fusion은 시작에 실패한 러너의 게임 오브젝트를 지운다. 세션·통계 컴포넌트가 함께 지워지지 않도록 러너는 매번 별도 오브젝트에 만든다.
    private Task<StartGameResult> StartRunner(GameMode mode)
    {
        var runnerObject = new GameObject("NetworkRunner");
        runnerObject.transform.SetParent(transform, false);
        Runner = runnerObject.AddComponent<NetworkRunner>();
        Runner.ProvideInput = false;

        return Runner.StartGame(new StartGameArgs
        {
            GameMode = mode,
            SessionName = sessionName,
            SceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>(),
        });
    }

    private void OnDestroy()
    {
        if (Runner != null && Runner.IsRunning)
            Runner.Shutdown();
    }

    // 실행 인자 우선, 없으면 인스펙터 기본값을 쓴다.
    public static GameMode ResolveMode(string[] arguments, GameMode fallback)
    {
        string value = ArgumentValue(arguments, ModeArgument);
        if (value == null) return fallback;

        return string.Equals(value, ClientModeValue, StringComparison.OrdinalIgnoreCase) ? GameMode.Client : GameMode.Host;
    }

    public static bool IsLiveSourceRequested(string[] arguments)
    {
        return FacialMocapInputArguments.Requested(arguments) == FacialMocapInputKind.Live;
    }

    private static string ArgumentValue(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments ?? Array.Empty<string>(), name);
        bool hasValue = index >= 0 && index + 1 < arguments.Length;
        return hasValue ? arguments[index + 1] : null;
    }

    private void UseLiveSourceIfRequested()
    {
        FacialMocapInputKind requested = FacialMocapInputArguments.Requested(Environment.GetCommandLineArgs());
        if (requested == FacialMocapInputKind.Default) return;

        bool isWebcam = requested == FacialMocapInputKind.Webcam;
        MonoBehaviour chosen = isWebcam ? webcamPacketSource : livePacketSource;
        if (chosen == null)
        {
            Debug.LogError($"[NetworkSession] {(isWebcam ? "웹캠 얼굴 추적" : "실시간 수신기")}이 지정되지 않아 녹화 재생을 계속 씁니다.");
            return;
        }

        chosen.gameObject.SetActive(true);
        if (!chosen.isActiveAndEnabled)
        {
            // 웹캠 장치 없음 등으로 켜는 순간 실패하면 녹화 재생을 계속 쓴다.
            Debug.LogError("[NetworkSession] 선택한 입력을 시작하지 못해 녹화 재생을 계속 씁니다.");
            return;
        }

        // 쓰지 않는 재생기를 꺼서 화면 손실률이 재생 값으로 표시되지 않게 한다.
        if (hostPacketSource != null) hostPacketSource.enabled = false;
        hostPacketSource = chosen;
        Debug.Log($"[NetworkSession] 호스트 입력: {(isWebcam ? "웹캠 얼굴 추적" : "iPhone 실시간 수신")}");
    }

    private void SpawnHostAvatar()
    {
        if (avatarPrefab == null)
        {
            Debug.LogError("[NetworkSession] 아바타 프리팹이 지정되지 않았습니다.");
            return;
        }

        // 프리팹은 씬 객체를 참조할 수 없으므로 생성 직전에 표정 공급원을 연결한다(애니메이터 Start보다 먼저).
        Runner.Spawn(avatarPrefab, onBeforeSpawned: (runner, spawned) =>
        {
            var animator = spawned.GetComponent<iFacialMocapAnimator>();
            if (animator != null) animator.packetSource = hostPacketSource;
        });
    }
}
#endif
