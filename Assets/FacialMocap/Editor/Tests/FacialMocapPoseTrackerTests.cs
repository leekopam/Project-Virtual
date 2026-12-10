using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class FacialMocapPoseTrackerTests
{
    [Test]
    public void ProcessPacket_StoresRemappedBlendShapes()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("jawOpen-80|mouthSmile_L-50|", swapLeftRightEye: false);

        Assert.That(tracker.BlendShapes["あ"], Is.EqualTo(80f));
        Assert.That(tracker.BlendShapes["笑い"], Is.EqualTo(50f));
    }

    [Test]
    public void ProcessPacket_SwapEyesExchangesBlinkDirection()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("eyeBlink_L-100|", swapLeftRightEye: true);

        Assert.That(tracker.BlendShapes["ウィンク右"], Is.EqualTo(100f));
        Assert.That(tracker.BlendShapes.ContainsKey("ウィンク"), Is.False);
    }

    [Test]
    public void ProcessPacket_SwapEyesOffKeepsBlinkDirection()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("eyeBlink_L-100|", swapLeftRightEye: false);

        Assert.That(tracker.BlendShapes["ウィンク"], Is.EqualTo(100f));
    }

    [Test]
    public void ProcessPacket_StoresNormalizedHeadEuler()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("head#190,-200,10,-0.03,-0.10,-0.65|", swapLeftRightEye: false);

        Assert.That(tracker.HeadEuler, Is.EqualTo(new Vector3(-170f, 160f, 10f)));
    }

    [Test]
    public void ProcessPacket_SwapEyesDoesNotExchangeEyeEuler()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("leftEye#1,2,3|rightEye#4,5,6|", swapLeftRightEye: true);

        Assert.That(tracker.LeftEyeEuler, Is.EqualTo(new Vector3(1f, 2f, 3f)));
        Assert.That(tracker.RightEyeEuler, Is.EqualTo(new Vector3(4f, 5f, 6f)));
    }

    [Test]
    public void ProcessPacket_IgnoresMalformedEntries()
    {
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket("jawOpen-70|broken||head#notanumber|", swapLeftRightEye: false);

        Assert.That(tracker.BlendShapes["あ"], Is.EqualTo(70f));
        Assert.That(tracker.BlendShapes.Count, Is.EqualTo(1));
        Assert.That(tracker.HeadEuler, Is.EqualTo(Vector3.zero));
    }

    [Test]
    public void NormalizeAngle_WrapsIntoSignedRange()
    {
        Assert.That(FacialMocapPoseTracker.NormalizeAngle(190f), Is.EqualTo(-170f));
        Assert.That(FacialMocapPoseTracker.NormalizeAngle(-200f), Is.EqualTo(160f));
        Assert.That(FacialMocapPoseTracker.NormalizeAngle(30f), Is.EqualTo(30f));
    }
}

public class FacialMocapBoneResolverTests
{
    [TestCase("LeftEye", true, true)]
    [TestCase("eye_L", true, true)]
    [TestCase("左目", true, true)]
    [TestCase("RightEye", true, false)]
    [TestCase("RightEye", false, true)]
    [TestCase("eye_R", false, true)]
    [TestCase("右目", false, true)]
    [TestCase("LeftEye", false, false)]
    [TestCase("Head", true, false)]
    public void IsEyeBoneName_MatchesKnownPatterns(string boneName, bool isLeft, bool expected)
    {
        Assert.That(FacialMocapBoneResolver.IsEyeBoneName(boneName, isLeft), Is.EqualTo(expected));
    }
}

public class UdpReceiveDiagnosticsTests
{
    [Test]
    public void NoteApplied_FirstPacketReportsReceiveStart()
    {
        var diagnostics = new UdpReceiveDiagnostics();
        var frame = new UdpMocapPacketFrame("jawOpen-0.5|", "10.0.0.1", "10.0.0.1", DateTime.UtcNow);

        Assert.That(diagnostics.NoteApplied(frame, 0f), Is.True);
        Assert.That(diagnostics.NoteApplied(frame, 0.1f), Is.False);
        Assert.That(diagnostics.IsReceiving, Is.True);

        UdpReceiveSnapshot snapshot = diagnostics.TakeSnapshot(0.5f);
        Assert.That(snapshot.State, Is.EqualTo(UdpReceiveState.Receiving));
        Assert.That(snapshot.SenderIPAddress, Is.EqualTo("10.0.0.1"));
        Assert.That(snapshot.TotalAppliedPackets, Is.EqualTo(2));
        Assert.That(snapshot.SecondsSinceLastPacket, Is.EqualTo(0.4f).Within(0.001f));
    }

    [Test]
    public void QueueSenderWarning_DrainsToLatestWarning()
    {
        var diagnostics = new UdpReceiveDiagnostics();
        var drained = new List<string>();

        diagnostics.QueueSenderWarning("경고1");
        diagnostics.QueueSenderWarning("경고2");
        diagnostics.DrainWarnings(drained);

        Assert.That(drained, Is.EqualTo(new[] { "경고1", "경고2" }));
        Assert.That(diagnostics.TakeSnapshot(0f).SenderWarning, Is.EqualTo("경고2"));

        diagnostics.DrainWarnings(drained);
        Assert.That(drained.Count, Is.EqualTo(2));
    }

    [Test]
    public void FatalError_TakesOnce()
    {
        var diagnostics = new UdpReceiveDiagnostics();

        diagnostics.QueueFatalError("소켓 오류");

        Assert.That(diagnostics.TryTakeFatalError(out string error), Is.True);
        Assert.That(error, Is.EqualTo("소켓 오류"));
        Assert.That(diagnostics.TryTakeFatalError(out _), Is.False);
    }

    [Test]
    public void ResetSession_RestoresDefaults()
    {
        var diagnostics = new UdpReceiveDiagnostics();
        var frame = new UdpMocapPacketFrame("jawOpen-0.5|", "10.0.0.1", "10.0.0.1", DateTime.UtcNow);
        diagnostics.NoteApplied(frame, 0f);

        diagnostics.ResetSession(lockFirstSender: true, hasIphoneIP: true, now: 1f);

        UdpReceiveSnapshot snapshot = diagnostics.TakeSnapshot(1f);
        Assert.That(snapshot.State, Is.EqualTo(UdpReceiveState.Stopped));
        Assert.That(snapshot.LockedSenderIPAddress, Is.EqualTo("정상 패킷 대기 중"));
        Assert.That(snapshot.StreamingRequestStatus, Is.EqualTo("시작 요청 대기 중"));
        Assert.That(snapshot.LastReceivedAt, Is.EqualTo("수신 기록 없음"));
    }
}
