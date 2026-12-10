using NUnit.Framework;

public class FacialMocapRecordingTests
{
    [Test]
    public void Format_RoundTripsTimeAndPacket()
    {
        const string Packet = "jawOpen-40|=head#-1.5,2,3,0,0,0|";

        Assert.That(FacialMocapRecordingFormat.TryFormatLine(1234, Packet, out string line), Is.True);
        Assert.That(FacialMocapRecordingFormat.TryParseLine(line, out long time, out string packet), Is.True);
        Assert.That(time, Is.EqualTo(1234));
        Assert.That(packet, Is.EqualTo(Packet));
    }

    [Test]
    public void Format_RejectsUnwritablePackets()
    {
        Assert.That(FacialMocapRecordingFormat.TryFormatLine(-1, "jawOpen-1|", out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryFormatLine(0, "", out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryFormatLine(0, "a\nb", out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryFormatLine(0, "a\tb", out _), Is.False);
    }

    [Test]
    public void Format_RejectsMalformedLines()
    {
        Assert.That(FacialMocapRecordingFormat.TryParseLine("", out _, out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryParseLine("abc\tjawOpen-1|", out _, out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryParseLine("-5\tjawOpen-1|", out _, out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryParseLine("100\t", out _, out _), Is.False);
        Assert.That(FacialMocapRecordingFormat.TryParseLine("jawOpen-1|", out _, out _), Is.False);
    }

    [Test]
    public void Timeline_ReturnsLatestDuePacketOnly()
    {
        FacialMocapRecordingTimeline timeline = FacialMocapRecordingTimeline.Parse(new[]
        {
            "0\tfirst|", "10\tsecond|", "20\tthird|", "50\tfourth|"
        });

        Assert.That(timeline.TryAdvance(25, out string packet), Is.True);
        Assert.That(packet, Is.EqualTo("third|"));
        Assert.That(timeline.TryAdvance(30, out _), Is.False);
        Assert.That(timeline.TryAdvance(50, out packet), Is.True);
        Assert.That(packet, Is.EqualTo("fourth|"));
        Assert.That(timeline.IsFinished, Is.True);
    }

    [Test]
    public void Timeline_SkipsBrokenAndOutOfOrderLines()
    {
        FacialMocapRecordingTimeline timeline = FacialMocapRecordingTimeline.Parse(new[]
        {
            "0\ta|", "broken", "30\tb|", "20\tc|", "40\td|"
        });

        Assert.That(timeline.PacketCount, Is.EqualTo(3));
        Assert.That(timeline.SkippedLineCount, Is.EqualTo(2));
    }

    [Test]
    public void Timeline_RewindReplaysFromStart()
    {
        FacialMocapRecordingTimeline timeline = FacialMocapRecordingTimeline.Parse(new[] { "0\ta|", "10\tb|" });
        timeline.TryAdvance(100, out _);

        timeline.Rewind();

        Assert.That(timeline.IsFinished, Is.False);
        Assert.That(timeline.TryAdvance(0, out string packet), Is.True);
        Assert.That(packet, Is.EqualTo("a|"));
    }
}
