using System.Collections.Generic;

// 최근 windowSeconds초 동안 더한 값의 합과 초당 평균. 10초 평균 대역폭·최근 손실률 표시에 쓴다.
// 측정 시작 후 windowSeconds가 지나기 전에는 지난 시간만큼으로 나눠 초반 값이 낮게 보이지 않게 한다.
public sealed class FacialMocapRollingWindow
{
    private readonly float windowSeconds;
    private readonly Queue<(float time, double amount)> samples = new Queue<(float time, double amount)>();
    private float firstSampleTime = float.NaN;
    private double sum;

    public FacialMocapRollingWindow(float windowSeconds)
    {
        this.windowSeconds = windowSeconds;
    }

    public void Add(float now, double amount)
    {
        if (float.IsNaN(firstSampleTime)) firstSampleTime = now;
        samples.Enqueue((now, amount));
        sum += amount;
        Trim(now);
    }

    public double Sum(float now)
    {
        Trim(now);
        return sum;
    }

    public double PerSecond(float now)
    {
        double elapsed = float.IsNaN(firstSampleTime) ? 0d : now - firstSampleTime;
        double span = elapsed < windowSeconds ? elapsed : windowSeconds;
        return span > 0d ? Sum(now) / span : 0d;
    }

    public void Clear()
    {
        samples.Clear();
        sum = 0d;
        firstSampleTime = float.NaN;
    }

    private void Trim(float now)
    {
        while (samples.Count > 0 && now - samples.Peek().time >= windowSeconds)
            sum -= samples.Dequeue().amount;
    }
}
