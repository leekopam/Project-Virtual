using System;
using NUnit.Framework;

public class DemoCaptureOptionsTests
{
    [Test]
    public void Parse_WithoutOutput_IsDisabledAndKeepsSceneSettings()
    {
        DemoCaptureOptions options = DemoCaptureOptions.Parse(new[] { "Player.exe", "-batchmode" });

        Assert.That(options.IsEnabled, Is.False);
        Assert.That(options.RecordingFileName, Is.Null);
        Assert.That(options.Loop, Is.Null);
        Assert.That(options.LossPercent, Is.Null);
        Assert.That(options.FilterEnabled, Is.Null);
    }

    [Test]
    public void Parse_ReadsAllOverrides()
    {
        DemoCaptureOptions options = DemoCaptureOptions.Parse(new[]
        {
            "Player.exe", "-capture-out", "C:/out", "-capture-seconds", "12.5", "-capture-fps", "15",
            "-capture-recording", "motion.txt", "-capture-loop", "0", "-capture-loss", "10", "-capture-filter", "1",
        });

        Assert.That(options.IsEnabled, Is.True);
        Assert.That(options.OutputFolder, Is.EqualTo("C:/out"));
        Assert.That(options.Seconds, Is.EqualTo(12.5f));
        Assert.That(options.Fps, Is.EqualTo(15f));
        Assert.That(options.RecordingFileName, Is.EqualTo("motion.txt"));
        Assert.That(options.Loop, Is.False);
        Assert.That(options.LossPercent, Is.EqualTo(10f));
        Assert.That(options.FilterEnabled, Is.True);
    }

    [Test]
    public void Parse_AlphaPngIsOffUnlessRequested()
    {
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o" }).SavesAlpha, Is.False);
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-alpha", "1" }).SavesAlpha, Is.True);
        Assert.Throws<ArgumentException>(() => DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-alpha", "2" }));
    }

    [Test]
    public void Parse_SpoutIsOffUnlessRequested()
    {
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o" }).SendsSpout, Is.False);
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-spout", "1" }).SendsSpout, Is.True);
        Assert.Throws<System.ArgumentException>(() => DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-spout", "yes" }));
    }

    [Test]
    public void Parse_AcceptsZeroLoss()
    {
        DemoCaptureOptions options = DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-loss", "0" });

        Assert.That(options.LossPercent, Is.EqualTo(0f));
    }

    [TestCase("-capture-seconds", "0")]
    [TestCase("-capture-seconds", "abc")]
    [TestCase("-capture-fps", "120")]
    [TestCase("-capture-loss", "-1")]
    [TestCase("-capture-loss", "101")]
    [TestCase("-capture-loop", "yes")]
    [TestCase("-capture-filter", "2")]
    public void Parse_RejectsInvalidValues(string name, string value)
    {
        Assert.Throws<ArgumentException>(() => DemoCaptureOptions.Parse(new[] { "-capture-out", "o", name, value }));
    }

    [Test]
    public void Parse_LiveInputIsOffUnlessRequested_AndRejectsReplayArguments()
    {
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o" }).UsesLiveInput, Is.False);
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-live", "1" }).UsesLiveInput, Is.True);
        Assert.Throws<ArgumentException>(() =>
            DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-live", "1", "-capture-recording", "a.txt" }));
    }

    [TestCase("-capture-seconds", "NaN")]
    [TestCase("-capture-seconds", "Infinity")]
    public void Parse_RejectsNonFiniteSeconds(string name, string value)
    {
        Assert.Throws<ArgumentException>(() => DemoCaptureOptions.Parse(new[] { "-capture-out", "o", name, value }));
    }

    [Test]
    public void Parse_AcceptsFpsUpperBound()
    {
        Assert.That(DemoCaptureOptions.Parse(new[] { "-capture-out", "o", "-capture-fps", "60" }).Fps, Is.EqualTo(60f));
    }

    [Test]
    public void Parse_RejectsMissingValue()
    {
        Assert.Throws<ArgumentException>(() => DemoCaptureOptions.Parse(new[] { "-capture-out" }));
        Assert.Throws<ArgumentException>(() => DemoCaptureOptions.Parse(new[] { "-capture-out", "-batchmode" }));
    }

    [Test]
    public void Parse_WithoutOutput_IgnoresOtherCaptureArguments()
    {
        DemoCaptureOptions options = DemoCaptureOptions.Parse(new[] { "-capture-fps", "999", "-capture-loop", "yes" });

        Assert.That(options.IsEnabled, Is.False);
    }
}
