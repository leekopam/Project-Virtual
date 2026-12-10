using NUnit.Framework;

public class FacialMocapInputArgumentsTests
{
    [Test]
    public void Requested_ReadsLiveWebcamAndDefault()
    {
        Assert.That(FacialMocapInputArguments.Requested(new[] { "app.exe", "-mocap-source", "Webcam" }), Is.EqualTo(FacialMocapInputKind.Webcam));
        Assert.That(FacialMocapInputArguments.Requested(new[] { "app.exe", "-mocap-source", "live" }), Is.EqualTo(FacialMocapInputKind.Live));
        Assert.That(FacialMocapInputArguments.Requested(new[] { "app.exe", "-mocap-source", "replay" }), Is.EqualTo(FacialMocapInputKind.Default));
        Assert.That(FacialMocapInputArguments.Requested(new[] { "app.exe", "-mocap-source" }), Is.EqualTo(FacialMocapInputKind.Default));
        Assert.That(FacialMocapInputArguments.Requested(null), Is.EqualTo(FacialMocapInputKind.Default));
    }
}
