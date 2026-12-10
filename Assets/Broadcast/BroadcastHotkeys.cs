using System.Collections.Generic;
using UnityEngine;

public enum BroadcastHotkeyKind
{
    None,
    Expression, // 같은 표정을 다시 누르면 끈다
    ClearExpression,
    Camera,
    Interaction, // Index는 AvatarInteractionKind 값
    ToggleStats, // Spout(게임 화면 캡처)로 OBS에 보낼 때 통계 글자를 숨긴다
}

public readonly struct BroadcastHotkey
{
    public readonly BroadcastHotkeyKind Kind;
    public readonly int Index;

    public BroadcastHotkey(BroadcastHotkeyKind kind, int index)
    {
        Kind = kind;
        Index = index;
    }
}

// 방송 핫키 표: F1~F3 표정, F4 표정 끄기, 1~3 카메라, T 소품 던지기, Y 쓰다듬기, F12 통계 표시. 키 → 동작 해석만 하고 실행은 컨트롤러가 한다.
public static class BroadcastHotkeys
{
    public const int NoExpression = -1;

    private static readonly Dictionary<KeyCode, BroadcastHotkey> Map = new Dictionary<KeyCode, BroadcastHotkey>
    {
        [KeyCode.F1] = new BroadcastHotkey(BroadcastHotkeyKind.Expression, 0),
        [KeyCode.F2] = new BroadcastHotkey(BroadcastHotkeyKind.Expression, 1),
        [KeyCode.F3] = new BroadcastHotkey(BroadcastHotkeyKind.Expression, 2),
        [KeyCode.F4] = new BroadcastHotkey(BroadcastHotkeyKind.ClearExpression, NoExpression),
        [KeyCode.Alpha1] = new BroadcastHotkey(BroadcastHotkeyKind.Camera, 0),
        [KeyCode.Alpha2] = new BroadcastHotkey(BroadcastHotkeyKind.Camera, 1),
        [KeyCode.Alpha3] = new BroadcastHotkey(BroadcastHotkeyKind.Camera, 2),
        [KeyCode.T] = new BroadcastHotkey(BroadcastHotkeyKind.Interaction, (int)AvatarInteractionKind.Throw),
        [KeyCode.Y] = new BroadcastHotkey(BroadcastHotkeyKind.Interaction, (int)AvatarInteractionKind.Pet),
        [KeyCode.F12] = new BroadcastHotkey(BroadcastHotkeyKind.ToggleStats, 0),
    };

    public static IEnumerable<KeyCode> Keys => Map.Keys;

    public static BroadcastHotkey Resolve(KeyCode key)
    {
        return Map.TryGetValue(key, out BroadcastHotkey hotkey) ? hotkey : default;
    }

    // 표정 키를 누른 뒤 켜져 있을 표정 번호
    public static int NextExpression(int current, BroadcastHotkey pressed)
    {
        if (pressed.Kind == BroadcastHotkeyKind.ClearExpression) return NoExpression;
        if (pressed.Kind != BroadcastHotkeyKind.Expression) return current;
        return current == pressed.Index ? NoExpression : pressed.Index;
    }
}
