using NUnit.Framework;

public class FacialMocapIdleMotionTests
{
    private const float FrameSeconds = 1f / 60f;

    [Test]
    public void Blink_HappensWithinIntervalAndStaysInRange()
    {
        var idleMotion = new FacialMocapIdleMotion(seed: 3);
        int blinkFrames = 0;
        float maxWeight = 0f;

        // 12초 동안 최소 간격 2.5초, 최대 간격 5.5초이므로 깜빡임은 2회 이상이어야 한다.
        for (float time = 0f; time < 12f; time += FrameSeconds)
        {
            float weight = idleMotion.AdvanceBlinkWeight(time);
            Assert.That(weight, Is.InRange(0f, 100f));
            if (weight > 0f) blinkFrames++;
            if (weight > maxWeight) maxWeight = weight;
        }

        Assert.That(blinkFrames, Is.GreaterThanOrEqualTo(2 * 5));
        Assert.That(maxWeight, Is.GreaterThan(80f));
    }

    [Test]
    public void Blink_DoesNotStartImmediately()
    {
        var idleMotion = new FacialMocapIdleMotion(seed: 1);

        Assert.That(idleMotion.AdvanceBlinkWeight(0f), Is.EqualTo(0f));
        Assert.That(idleMotion.AdvanceBlinkWeight(2f), Is.EqualTo(0f));
    }

    [Test]
    public void Breath_StaysWithinSmallPitch()
    {
        for (float time = 0f; time < 8f; time += 0.1f)
            Assert.That(FacialMocapIdleMotion.BreathPitch(time), Is.InRange(-1.5f, 1.5f));

        Assert.That(FacialMocapIdleMotion.BreathPitch(1f), Is.GreaterThan(1f));
    }
}
