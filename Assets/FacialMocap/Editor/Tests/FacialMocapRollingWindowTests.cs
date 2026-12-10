using NUnit.Framework;

public class FacialMocapRollingWindowTests
{
    [Test]
    public void PerSecond_AveragesOverWindowAndDropsOldSamples()
    {
        var window = new FacialMocapRollingWindow(windowSeconds: 10f);
        for (int second = 0; second <= 20; second++)
            window.Add(second, second < 10 ? 1000d : 2000d);

        // 창은 (now-10초, now] 구간이라 11~20초(2000씩 10개)만 남는다.
        Assert.That(window.Sum(20f), Is.EqualTo(20000d));
        Assert.That(window.PerSecond(20f), Is.EqualTo(2000d).Within(0.001d));
    }

    [Test]
    public void PerSecond_BeforeWindowFills_DividesByElapsedTime()
    {
        var window = new FacialMocapRollingWindow(windowSeconds: 10f);
        window.Add(0f, 500d);
        window.Add(2f, 500d);

        Assert.That(window.PerSecond(2f), Is.EqualTo(500d).Within(0.001d));
        Assert.That(new FacialMocapRollingWindow(10f).PerSecond(5f), Is.EqualTo(0d));
    }
}
