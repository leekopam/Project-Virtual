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
    public readonly int PropCount;          // 한 번에 나오는 소품 수(던지기는 연달아 던지는 개수)
    public readonly float PropInterval;     // 소품끼리 출발 간격(초)

    public AvatarInteractionSpec(AvatarInteractionKind kind, float propSeconds, float reactionStart, float reactionSeconds,
        IReadOnlyDictionary<string, float> reactionWeights, int propCount = 1, float propInterval = 0f)
    {
        PropCount = Mathf.Max(1, propCount);
        PropInterval = Mathf.Max(0f, propInterval);
        Kind = kind;
        PropSeconds = propSeconds;
        ReactionStart = reactionStart;
        ReactionSeconds = reactionSeconds;
        ReactionWeights = reactionWeights;
    }

    public float LastPropStart => (PropCount - 1) * PropInterval;
    public float TotalSeconds => Mathf.Max(LastPropStart + PropSeconds, ReactionStart + ReactionSeconds);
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

    // 맞은 머리가 밀렸다 돌아오는 움직임(VTube Studio 던지기 도구의 넉백·복귀, Warudo 피격 반응을 참고).
    // 0.07초에 가장 크게 밀리고 약 0.4초 안에 원래 자세로 돌아온다. 소품마다 더하고, 겹쳐도 상한을 넘지 않는다.
    public const float KnockPeakSeconds = 0.07f;
    public const float KnockPitchDegrees = 16f; // 이마를 맞아 고개가 뒤로 젖혀지는 각도
    public const float KnockRollDegrees = 12f;  // 맞은 반대쪽으로 갸웃하는 각도
    public const float KnockYawDegrees = 10f;   // 맞은 반대쪽으로 고개가 돌아가는 각도
    public const float KnockMaxScale = 1.6f;    // 연달아 맞아도 한 번의 1.6배까지만 밀린다

    // 던지기: 0.15초 간격으로 4개를 던지고, 마지막 소품이 맞은 뒤 0.8초까지 놀란 표정을 이어 간다.
    private const int ThrowCount = 4;
    private const float ThrowInterval = 0.15f;
    private const float ThrowFlightSeconds = 0.45f;
    private const float ThrowReactionAfterLastHit = 0.8f;

    private static readonly AvatarInteractionSpec ThrowSpec = new AvatarInteractionSpec(
        AvatarInteractionKind.Throw, propSeconds: ThrowFlightSeconds, reactionStart: ThrowFlightSeconds,
        reactionSeconds: (ThrowCount - 1) * ThrowInterval + ThrowReactionAfterLastHit,
        new Dictionary<string, float>
        {
            ["eyeWide_L"] = 100f, ["eyeWide_R"] = 100f,
            ["browInnerUp"] = 90f, ["browOuterUp_L"] = 80f, ["browOuterUp_R"] = 80f,
            ["jawOpen"] = 45f, ["mouthFunnel"] = 40f,
        }, ThrowCount, ThrowInterval);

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

        return new AvatarInteractionState(true, PropProgress(spec, 0, elapsedSeconds), ReactionBlend(spec, elapsedSeconds));
    }

    // index번째 소품의 진행도: 출발 전 0, 비행 중 0~1, 소품 구간이 끝나면 1.
    public static float PropProgress(AvatarInteractionSpec spec, int index, float elapsedSeconds)
    {
        return Mathf.Clamp01((elapsedSeconds - index * spec.PropInterval) / spec.PropSeconds);
    }

    // index번째 소품이 날아오는 쪽: 오른쪽 1, 왼쪽 -1. 시드에 따라 번갈아 바뀐다.
    public static float ThrowSide(int seed, int index)
    {
        return ((seed + index) & 1) == 0 ? 1f : -1f;
    }

    // 맞은 뒤 지난 시간 → 밀림 정도(0~1). 맞기 전 0, KnockPeakSeconds에 1, 이후 지수적으로 줄어든다.
    public static float KnockCurve(float secondsSinceHit)
    {
        if (secondsSinceHit <= 0f) return 0f;

        float x = secondsSinceHit / KnockPeakSeconds;
        return x * Mathf.Exp(1f - x);
    }

    // 머리 밀림 각도(도): x = 뒤로 젖힘(아바타 오른쪽 축 기준, 음수가 위를 봄), y = 좌우 돌림, z = 갸웃.
    // 시간과 시드만으로 정해져 호스트·원격 화면이 같은 움직임을 그린다. 던지기 외에는 0.
    public static Vector3 HeadKnock(AvatarInteractionSpec spec, int seed, float elapsedSeconds)
    {
        if (spec.Kind != AvatarInteractionKind.Throw) return Vector3.zero;

        float pitch = 0f;
        float yaw = 0f;
        float roll = 0f;
        for (int i = 0; i < spec.PropCount; i++)
        {
            float k = KnockCurve(elapsedSeconds - HitTime(spec, i));
            float side = ThrowSide(seed, i);
            pitch -= KnockPitchDegrees * k;
            yaw -= KnockYawDegrees * side * k;
            roll += KnockRollDegrees * side * k;
        }

        return ClampKnock(new Vector3(pitch, yaw, roll));
    }

    // 여러 소품·상호작용의 넉백을 더한 값이 한 번의 KnockMaxScale배를 넘지 않게 자른다.
    public static Vector3 ClampKnock(Vector3 knock)
    {
        return new Vector3(
            Mathf.Clamp(knock.x, -KnockPitchDegrees * KnockMaxScale, 0f),
            Mathf.Clamp(knock.y, -KnockYawDegrees * KnockMaxScale, KnockYawDegrees * KnockMaxScale),
            Mathf.Clamp(knock.z, -KnockRollDegrees * KnockMaxScale, KnockRollDegrees * KnockMaxScale));
    }

    // index번째 소품이 머리에 닿는 시각(트리거 기준 초).
    public static float HitTime(AvatarInteractionSpec spec, int index)
    {
        return index * spec.PropInterval + spec.PropSeconds;
    }

    // 시드가 같으면 어느 PC에서든 같은 소품 순서를 고른다(원격 화면도 같은 소품을 보게). 바로 앞과 같은 소품은 피한다.
    public static int[] PickProps(int seed, int count, int catalogSize)
    {
        var picks = new int[catalogSize > 0 ? Mathf.Max(0, count) : 0];
        for (int i = 0; i < picks.Length; i++)
        {
            int pick = (int)(Hash(seed, i) % (uint)catalogSize);
            bool repeatsPrevious = i > 0 && catalogSize > 1 && pick == picks[i - 1];
            picks[i] = repeatsPrevious ? (pick + 1) % catalogSize : pick;
        }

        return picks;
    }

    // 정수만 쓰는 해시라 런타임·플랫폼이 달라도 같은 값이 나온다(System.Random 구현 차이 회피).
    private static uint Hash(int seed, int index)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u + (uint)index * 0x85EBCA77u;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return h;
        }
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
