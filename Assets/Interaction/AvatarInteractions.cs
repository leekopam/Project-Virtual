using System.Collections.Generic;
using UnityEngine;

public enum AvatarInteractionKind
{
    Throw, // 소품이 날아와 머리에 맞으면 놀란다
    Pet,   // 손이 머리를 쓰다듬는 동안 웃는다
}

// 상호작용 하나의 시간표와 반응 표정. 소품 구간과 반응 구간을 같은 구조로 다뤄 던지기·쓰다듬기가 공유한다.
public sealed class AvatarInteractionSpec
{
    public readonly AvatarInteractionKind Kind;
    public readonly float PropSeconds;      // 소품이 움직이는 시간(던지기는 비행 시간 = 맞는 시점)
    public readonly float ReactionStart;    // 반응 표정이 시작하는 시점
    public readonly float ReactionSeconds;  // 반응 표정 길이
    public readonly IReadOnlyDictionary<string, float> ReactionWeights; // iFacialMocap 이름, 0~100

    public AvatarInteractionSpec(AvatarInteractionKind kind, float propSeconds, float reactionStart, float reactionSeconds,
        IReadOnlyDictionary<string, float> reactionWeights)
    {
        Kind = kind;
        PropSeconds = propSeconds;
        ReactionStart = reactionStart;
        ReactionSeconds = reactionSeconds;
        ReactionWeights = reactionWeights;
    }

    public float TotalSeconds => Mathf.Max(PropSeconds, ReactionStart + ReactionSeconds);
}

public readonly struct AvatarInteractionState
{
    public readonly bool IsActive;
    public readonly float PropProgress;   // 0~1, 소품 구간이 끝나면 1
    public readonly float ReactionBlend;  // 반응 표정 혼합 비율 0~1

    public AvatarInteractionState(bool isActive, float propProgress, float reactionBlend)
    {
        IsActive = isActive;
        PropProgress = propProgress;
        ReactionBlend = reactionBlend;
    }
}

// 트리거 시점부터 지난 시간 → 소품 진행도·반응 비율. 엔진 객체 없이 계산만 한다.
public static class AvatarInteractions
{
    public const float ReactionRampInSeconds = 0.08f;
    public const float ReactionRampOutSeconds = 0.2f;

    private static readonly AvatarInteractionSpec ThrowSpec = new AvatarInteractionSpec(
        AvatarInteractionKind.Throw, propSeconds: 0.45f, reactionStart: 0.45f, reactionSeconds: 0.8f,
        new Dictionary<string, float>
        {
            ["eyeWide_L"] = 100f, ["eyeWide_R"] = 100f,
            ["browInnerUp"] = 90f, ["browOuterUp_L"] = 80f, ["browOuterUp_R"] = 80f,
            ["jawOpen"] = 45f, ["mouthFunnel"] = 40f,
        });

    private static readonly AvatarInteractionSpec PetSpec = new AvatarInteractionSpec(
        AvatarInteractionKind.Pet, propSeconds: 1.6f, reactionStart: 0.2f, reactionSeconds: 1.5f,
        new Dictionary<string, float>
        {
            ["mouthSmile_L"] = 90f, ["mouthSmile_R"] = 90f,
            ["eyeBlink_L"] = 75f, ["eyeBlink_R"] = 75f,
            ["cheekSquint_L"] = 50f, ["cheekSquint_R"] = 50f,
        });

    public static AvatarInteractionSpec Get(AvatarInteractionKind kind)
    {
        return kind == AvatarInteractionKind.Pet ? PetSpec : ThrowSpec;
    }

    public static AvatarInteractionState Evaluate(AvatarInteractionSpec spec, float elapsedSeconds)
    {
        bool isActive = elapsedSeconds >= 0f && elapsedSeconds < spec.TotalSeconds;
        if (!isActive) return new AvatarInteractionState(false, elapsedSeconds < 0f ? 0f : 1f, 0f);

        float propProgress = Mathf.Clamp01(elapsedSeconds / spec.PropSeconds);
        return new AvatarInteractionState(true, propProgress, ReactionBlend(spec, elapsedSeconds));
    }

    private static float ReactionBlend(AvatarInteractionSpec spec, float elapsedSeconds)
    {
        float t = elapsedSeconds - spec.ReactionStart;
        if (t < 0f || t > spec.ReactionSeconds) return 0f;

        float rampIn = Mathf.Clamp01(t / ReactionRampInSeconds);
        float rampOut = Mathf.Clamp01((spec.ReactionSeconds - t) / ReactionRampOutSeconds);
        return Mathf.Min(rampIn, rampOut);
    }
}
