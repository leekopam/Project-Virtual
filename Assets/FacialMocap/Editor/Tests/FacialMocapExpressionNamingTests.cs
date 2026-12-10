using NUnit.Framework;

public class FacialMocapExpressionNamingTests
{
    [Test]
    public void ArKit_ConvertsSidedNamesAndKeepsOthers()
    {
        Assert.That(Remap("eyeBlink_L", false), Is.EqualTo("eyeBlinkLeft"));
        Assert.That(Remap("mouthSmile_R", false), Is.EqualTo("mouthSmileRight"));
        Assert.That(Remap("jawOpen", false), Is.EqualTo("jawOpen"));
        Assert.That(Remap("tongueOut", false), Is.EqualTo("tongueOut"));
    }

    [Test]
    public void ArKit_MirrorSwapsEverySidedName()
    {
        Assert.That(Remap("eyeLookIn_L", true), Is.EqualTo("eyeLookInRight"));
        Assert.That(Remap("cheekSquint_R", true), Is.EqualTo("cheekSquintLeft"));
        Assert.That(Remap("mouthLeft", true), Is.EqualTo("mouthLeft"));
    }

    [Test]
    public void MmdPreset_KeepsExistingMapping()
    {
        Assert.That(FacialMocapExpressionRemapper.Remap("jawOpen", false), Is.EqualTo("あ"));
        Assert.That(FacialMocapExpressionRemapper.Remap("eyeBlink_L", true), Is.EqualTo("ウィンク右"));
        Assert.That(FacialMocapExpressionRemapper.Remap("mouthSmile_L", true), Is.EqualTo("笑い"));
    }

    [Test]
    public void Tracker_UsesArKitNamesWhenRequested()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("eyeBlink_L-60|jawOpen-30|", false, FacialMocapExpressionNaming.ArKit);

        Assert.That(tracker.BlendShapes["eyeBlinkLeft"], Is.EqualTo(60f));
        Assert.That(tracker.BlendShapes["jawOpen"], Is.EqualTo(30f));
    }

    [Test]
    public void Tracker_ReadsNamesCorrectlyWhenOrderChanges()
    {
        var tracker = new FacialMocapPoseTracker();
        tracker.ProcessPacket("jawOpen-10|cheekPuff-20|", false, FacialMocapExpressionNaming.ArKit);

        tracker.ProcessPacket("cheekPuff-70|jawOpen-40|", false, FacialMocapExpressionNaming.ArKit);

        Assert.That(tracker.BlendShapes["jawOpen"], Is.EqualTo(40f));
        Assert.That(tracker.BlendShapes["cheekPuff"], Is.EqualTo(70f));
        Assert.That(tracker.BlendShapes.Count, Is.EqualTo(2));
    }

    [Test]
    public void Tracker_ParsesHeadAndEyesWithoutSplitting()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("jawOpen-1|=head#1.5,-2.25,3,0.1,0.2,0.3|rightEye#4,5,6|leftEye#7,8,9|", false);

        Assert.That(tracker.HeadEuler.x, Is.EqualTo(1.5f).Within(1e-4f));
        Assert.That(tracker.HeadEuler.y, Is.EqualTo(-2.25f).Within(1e-4f));
        Assert.That(tracker.RightEyeEuler.z, Is.EqualTo(6f));
        Assert.That(tracker.LeftEyeEuler.x, Is.EqualTo(7f));
    }

    private static string Remap(string name, bool mirror)
    {
        return FacialMocapExpressionRemapper.Remap(name, mirror, FacialMocapExpressionNaming.ArKit);
    }
}
