// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using System.Globalization;
using Fusion;
using UnityEngine;

// 소품 상호작용을 호스트가 소유하고 모든 화면에서 같은 소품을 재생한다. 누구든 T·Y 키로 호스트에 요청한다.
// 반응 표정은 호스트 애니메이터의 표정 층에 들어가 기존 표정 프레임으로 원격에 보이므로, 여기서는 소품 재생 신호만 보낸다.
// 확인용으로 -auto-interaction <초>를 주면 호스트가 그 간격마다 던지기·쓰다듬기를 번갈아 실행한다.
public sealed class FacialMocapInteractionDirector : NetworkBehaviour
{
    private const string AutoArgument = "-auto-interaction";

    public AvatarInteractionPlayer player;

    [Networked] public int Sequence { get; private set; }
    [Networked] public int Kind { get; private set; }

    private int playedSequence;
    private float autoIntervalSeconds;
    private float nextAutoTime;

    public override void Spawned()
    {
        playedSequence = Sequence; // 늦게 들어온 클라이언트는 지난 상호작용을 다시 재생하지 않는다
        autoIntervalSeconds = HasStateAuthority ? ReadAutoInterval() : 0f;
        nextAutoTime = Time.time + autoIntervalSeconds;
        if (player == null) Debug.LogWarning("[InteractionDirector] AvatarInteractionPlayer가 연결되지 않았습니다.");
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid) return;

        foreach (KeyCode key in BroadcastHotkeys.Keys)
        {
            BroadcastHotkey hotkey = BroadcastHotkeys.Resolve(key);
            if (hotkey.Kind == BroadcastHotkeyKind.Interaction && Input.GetKeyDown(key))
                RPC_Request(hotkey.Index);
        }

        bool isAutoDue = autoIntervalSeconds > 0f && Time.time >= nextAutoTime;
        if (!isAutoDue) return;

        nextAutoTime = Time.time + autoIntervalSeconds; // 프레임이 크게 끊겨도 밀린 요청을 몰아 보내지 않는다
        RPC_Request(Sequence % 2 == 0 ? (int)AvatarInteractionKind.Throw : (int)AvatarInteractionKind.Pet);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Request(int kind)
    {
        bool isKnownKind = System.Enum.IsDefined(typeof(AvatarInteractionKind), kind);
        if (!isKnownKind) return;

        Kind = kind;
        Sequence++;
    }

    public override void Render()
    {
        if (player == null || playedSequence == Sequence) return;

        playedSequence = Sequence;
        player.Play((AvatarInteractionKind)Kind, Sequence); // 순번이 같으면 모든 화면에서 같은 소품이 나온다
    }

    private static float ReadAutoInterval()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != AutoArgument) continue;
            if (float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) && seconds > 0f)
                return seconds;
            Debug.LogWarning($"[InteractionDirector] {AutoArgument} 값이 잘못되었습니다: {args[i + 1]}");
        }

        return 0f;
    }
}
#endif
