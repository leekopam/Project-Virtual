using System;

// 추적 값과 기본 자세를 섞는 비율(1 = 추적, 0 = 기본 자세).
// 입력이 끊기거나 다시 잡힐 때 목표를 한 번에 바꾸면 필터가 큰 변화를 빠른 움직임으로 보고 거의 그대로 통과시켜
// 순간 이동처럼 보이므로, 비율을 지수적으로 따라가게 해 목표 자체가 서서히 바뀌게 한다(VMagicMirror 방식 참고).
public sealed class FacialMocapTrackingWeight
{
    private readonly float ratePerSecond;

    // ratePerSecond: 클수록 빨리 따라간다. 3이면 약 1초, 6이면 약 0.5초에 95%에 도달한다.
    public FacialMocapTrackingWeight(float ratePerSecond)
    {
        if (ratePerSecond <= 0f) throw new ArgumentOutOfRangeException(nameof(ratePerSecond));
        this.ratePerSecond = ratePerSecond;
    }

    // 첫 입력 전에는 기본 자세에서 출발한다.
    public float Value { get; private set; }

    // 프레임 길이가 달라도 같은 시간이 지나면 같은 값이 되도록 지수 감쇠로 계산한다.
    public void Advance(bool isTracking, float deltaTime)
    {
        if (deltaTime <= 0f) return;

        float goal = isTracking ? 1f : 0f;
        float follow = 1f - (float)Math.Exp(-ratePerSecond * deltaTime);
        Value += (goal - Value) * follow;
    }
}
