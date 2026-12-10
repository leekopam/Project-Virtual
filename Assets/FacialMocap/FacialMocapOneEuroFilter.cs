using System;

// 속도에 따라 차단 주파수를 바꾸는 저역 통과 필터(One Euro, Casiez 2012).
// 느린 움직임은 떨림을 강하게 줄이고, 빠른 움직임은 지연을 줄인다.
public sealed class FacialMocapOneEuroFilter
{
    private const float DerivativeCutoffHz = 1f;

    private float previousValue;
    private float previousDerivative;
    private bool hasPrevious;

    public float LastValue => previousValue;

    // 이전 값을 지정해 필터를 다시 시작한다. 첫 출력이 이 값에서 출발한다.
    public void Reset(float value)
    {
        previousValue = value;
        previousDerivative = 0f;
        hasPrevious = true;
    }

    public float Filter(float value, float deltaTime, float minCutoffHz, float beta)
    {
        if (!hasPrevious)
        {
            Reset(value);
            return value;
        }

        if (deltaTime <= 0f) return previousValue;

        float derivative = (value - previousValue) / deltaTime;
        previousDerivative = Lerp(previousDerivative, derivative, Alpha(DerivativeCutoffHz, deltaTime));

        float cutoffHz = Math.Max(minCutoffHz, 0.0001f) + Math.Max(beta, 0f) * Math.Abs(previousDerivative);
        previousValue = Lerp(previousValue, value, Alpha(cutoffHz, deltaTime));
        return previousValue;
    }

    private static float Alpha(float cutoffHz, float deltaTime)
    {
        float timeConstant = 1f / (2f * (float)Math.PI * cutoffHz);
        return 1f / (1f + timeConstant / deltaTime);
    }

    private static float Lerp(float from, float to, float amount)
    {
        return from + (to - from) * amount;
    }
}
