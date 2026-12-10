using System;
using Fusion;
using UnityEngine;

// Fusion Host 세션을 시작하고, 호스트는 아바타를 생성해 자기 표정 공급원(UDPReceiver 또는 재생기)에 연결한다.
// 실행 인자 "-fusion-mode client"로 같은 빌드를 시청 클라이언트로 띄울 수 있다.
public sealed class FacialMocapNetworkSession : MonoBehaviour
{
    private const string ModeArgument = "-fusion-mode";
    private const string ClientModeValue = "client";

    [Tooltip("FacialMocapNetworkAvatar와 iFacialMocapAnimator가 붙은 네트워크 아바타 프리팹")]
    public NetworkObject avatarPrefab;

    [Tooltip("호스트 아바타가 받을 표정 공급원(UDPReceiver 또는 FacialMocapPacketReplayer)")]
    public MonoBehaviour hostPacketSource;

    [Tooltip("실행 인자가 없을 때의 시작 방식")]
    public GameMode defaultMode = GameMode.Host;

    [Tooltip("같은 이름의 세션에 호스트와 시청 클라이언트가 모인다.")]
    public string sessionName = "project-virtual";

    public NetworkRunner Runner { get; private set; }

    private async void Start()
    {
        GameMode mode = ResolveMode(Environment.GetCommandLineArgs(), defaultMode);
        Runner = gameObject.AddComponent<NetworkRunner>();
        Runner.ProvideInput = false;

        StartGameResult result = await Runner.StartGame(new StartGameArgs
        {
            GameMode = mode,
            SessionName = sessionName,
            SceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>(),
        });

        if (!result.Ok)
        {
            Debug.LogError($"[NetworkSession] 세션 시작 실패: {result.ShutdownReason} {result.ErrorMessage}");
            return;
        }

        Debug.Log($"[NetworkSession] 세션 시작: {mode}, 세션 '{sessionName}'");
        if (Runner.IsServer)
            SpawnHostAvatar();
    }

    private void OnDestroy()
    {
        if (Runner != null && Runner.IsRunning)
            Runner.Shutdown();
    }

    // 실행 인자 우선, 없으면 인스펙터 기본값을 쓴다.
    public static GameMode ResolveMode(string[] arguments, GameMode fallback)
    {
        int index = Array.IndexOf(arguments ?? Array.Empty<string>(), ModeArgument);
        bool hasValue = index >= 0 && index + 1 < arguments.Length;
        if (!hasValue) return fallback;

        return string.Equals(arguments[index + 1], ClientModeValue, StringComparison.OrdinalIgnoreCase)
            ? GameMode.Client
            : GameMode.Host;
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
