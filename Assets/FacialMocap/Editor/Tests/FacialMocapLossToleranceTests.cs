using NUnit.Framework;
using UnityEngine;

public class FacialMocapLossToleranceTests
{
    private const int RollCount = 10000;

    [Test]
    public void LossSimulator_DropsAboutRequestedRatio()
    {
        var simulator = new FacialMocapLossSimulator(seed: 1234);
        int dropped = 0;
        for (int roll = 0; roll < RollCount; roll++)
            if (simulator.ShouldDrop(10f)) dropped++;

        Assert.That(dropped / (float)RollCount, Is.InRange(0.09f, 0.11f));
    }

    [Test]
    public void LossSimulator_ZeroAndFullAreExact()
    {
        var simulator = new FacialMocapLossSimulator(seed: 1);
        for (int roll = 0; roll < 1000; roll++)
        {
            Assert.That(simulator.ShouldDrop(0f), Is.False);
            Assert.That(simulator.ShouldDrop(FacialMocapLossSimulator.MaxLossPercent), Is.True);
        }
    }

    [Test]
    public void LossSimulator_RestartRepeatsSameDrops()
    {
        var simulator = new FacialMocapLossSimulator(seed: 7);
        var first = new bool[200];
        for (int roll = 0; roll < first.Length; roll++) first[roll] = simulator.ShouldDrop(30f);

        simulator.Restart();

        for (int roll = 0; roll < first.Length; roll++)
            Assert.That(simulator.ShouldDrop(30f), Is.EqualTo(first[roll]));
    }

    [Test]
    public void HeadStepMeter_RecordsLargestFrameStep()
    {
        var gameObject = new GameObject("HeadStepMeterTest");
        try
        {
            var meter = gameObject.AddComponent<FacialMocapHeadStepMeter>();
            meter.Sample(Quaternion.identity);
            meter.Sample(Quaternion.Euler(0f, 2f, 0f));
            meter.Sample(Quaternion.Euler(0f, 7f, 0f));
            meter.Sample(Quaternion.Euler(0f, 8f, 0f));

            Assert.That(meter.MaxStepDegrees, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(meter.SampleCount, Is.EqualTo(3));

            meter.ResetMeasurement();
            meter.Sample(Quaternion.Euler(0f, 90f, 0f));
            Assert.That(meter.MaxStepDegrees, Is.EqualTo(0f));
        }
        finally
        {
            Object.DestroyImmediate(gameObject);
        }
    }
}
