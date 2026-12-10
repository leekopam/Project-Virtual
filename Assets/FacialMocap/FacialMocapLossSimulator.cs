using System;

// 손실 내성 비교용 패킷 버림 판정. 같은 시드면 같은 패킷을 버려 0%·10% 결과를 같은 조건으로 비교할 수 있다.
public sealed class FacialMocapLossSimulator
{
    public const float MaxLossPercent = 100f;

    private readonly int seed;
    private Random random;

    public FacialMocapLossSimulator(int seed)
    {
        this.seed = seed;
        Restart();
    }

    // 재생을 처음부터 다시 할 때 버림 순서도 처음부터 반복한다.
    public void Restart()
    {
        random = new Random(seed);
    }

    // 손실률이 0이어도 난수를 하나 소비해, 손실률만 바꾼 두 실행의 버림 순서가 같은 난수열을 쓰게 한다.
    public bool ShouldDrop(float lossPercent)
    {
        double roll = random.NextDouble() * MaxLossPercent;
        return roll < lossPercent;
    }
}
