using System;
using NUnit.Framework;

public class FacialMocapTrackingWeightTests
{
    private const float HeadRate = 3f;

    [Test]
    public void StartsAtNeutral()
    {
        Assert.That(new FacialMocapTrackingWeight(HeadRate).Value, Is.Zero);
    }

    [Test]
    public void Loss_DecaysGraduallyInsteadOfSnapping()
    {
        var weight = Tracked(HeadRate);

        // 끊긴 직후 0.13초(4프레임)에 거의 끝나던 기존 복귀와 달리 절반 이상 남아 있고, 1초 뒤에는 95% 가까이 돌아간다.
        Advance(weight, false, 0.13f, 1f / 30f);
        Assert.That(weight.Value, Is.GreaterThan(0.6f));
        Advance(weight, false, 0.87f, 1f / 30f);
        Assert.That(weight.Value, Is.LessThan(0.06f));
    }

    [Test]
    public void Recovery_BlendsBackOverAboutOneSecond()
    {
        var weight = Tracked(HeadRate);
        Advance(weight, false, 3f, 1f / 30f);

        Advance(weight, true, 0.1f, 1f / 30f);
        Assert.That(weight.Value, Is.LessThan(0.3f));
        Advance(weight, true, 0.9f, 1f / 30f);
        Assert.That(weight.Value, Is.GreaterThan(0.94f));
    }

    [Test]
    public void SameElapsedTimeGivesSameValueAtAnyFrameRate()
    {
        var at30 = Tracked(HeadRate);
        var at144 = Tracked(HeadRate);

        Advance(at30, false, 0.5f, 1f / 30f);
        Advance(at144, false, 0.5f, 1f / 144f);

        Assert.That(at144.Value, Is.EqualTo(at30.Value).Within(1e-3f));
    }

    [Test]
    public void ZeroOrNegativeFrameTimeKeepsValue()
    {
        var weight = Tracked(HeadRate);
        float before = weight.Value;

        weight.Advance(false, 0f);
        weight.Advance(false, -1f);

        Assert.That(weight.Value, Is.EqualTo(before));
    }

    [Test]
    public void RejectsNonPositiveRate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FacialMocapTrackingWeight(0f));
    }

    private static FacialMocapTrackingWeight Tracked(float rate)
    {
        var weight = new FacialMocapTrackingWeight(rate);
        Advance(weight, true, 10f, 1f / 30f);
        return weight;
    }

    private static void Advance(FacialMocapTrackingWeight weight, bool isTracking, float seconds, float frameSeconds)
    {
        int frames = (int)Math.Round(seconds / frameSeconds);
        for (int frame = 0; frame < frames; frame++)
            weight.Advance(isTracking, frameSeconds);
    }
}
