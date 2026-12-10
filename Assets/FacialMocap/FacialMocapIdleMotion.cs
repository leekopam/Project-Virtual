using System;

// 입력이 끊긴 동안 아바타가 굳어 보이지 않도록 자동 깜빡임과 호흡을 만든다.
public sealed class FacialMocapIdleMotion
{
    private const float BlinkDurationSeconds = 0.3f; // 필터를 거쳐도 끝까지 감기도록 실제 깜빡임 범위(0.1~0.4초) 안에서 길게 잡는다.
    private const float MinBlinkIntervalSeconds = 2.5f;
    private const float MaxBlinkIntervalSeconds = 5.5f;
    private const float BreathCycleSeconds = 4f;
    private const float BreathPitchDegrees = 1.5f;

    private readonly Random random;
    private float nextBlinkStart = float.NaN;

    public FacialMocapIdleMotion(int seed)
    {
        random = new Random(seed);
    }

    // 현재 시각의 깜빡임 가중치(0~100)를 돌려주고, 깜빡임이 끝나면 다음 일정을 잡는다.
    public float AdvanceBlinkWeight(float timeSeconds)
    {
        if (float.IsNaN(nextBlinkStart) || timeSeconds >= nextBlinkStart + BlinkDurationSeconds)
            nextBlinkStart = timeSeconds + NextBlinkInterval();

        float progress = (timeSeconds - nextBlinkStart) / BlinkDurationSeconds;
        bool isBlinking = progress >= 0f && progress <= 1f;
        if (!isBlinking) return 0f;

        // 감았다 뜨는 삼각형 곡선: 중간에서 완전히 감긴다.
        float closedness = 1f - Math.Abs(2f * progress - 1f);
        return closedness * FacialMocapBlendShapeParser.MaxWeight;
    }

    // 숨쉬기에 맞춘 머리 끄덕임 각도(도).
    public static float BreathPitch(float timeSeconds)
    {
        double phase = 2d * Math.PI * timeSeconds / BreathCycleSeconds;
        return (float)(Math.Sin(phase) * BreathPitchDegrees);
    }

    private float NextBlinkInterval()
    {
        double range = MaxBlinkIntervalSeconds - MinBlinkIntervalSeconds;
        return (float)(MinBlinkIntervalSeconds + random.NextDouble() * range);
    }
}
