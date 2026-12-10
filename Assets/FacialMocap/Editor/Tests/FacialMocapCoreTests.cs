using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using UnityEngine;

public class FacialMocapCoreTests
{
    private const string ProfileName = "CodexFacialMocapCoreTests";
    private const string StoragePrefix = "ProjectVirtual.iFacialMocap.Calibration.v2." + ProfileName + ".";

    private static readonly string[] CalibrationKeys =
    {
        "offset.x", "offset.y", "offset.z",
        "multiplier.x", "multiplier.y", "multiplier.z",
        "headSensitivity",
        "additionalOffset.x", "additionalOffset.y", "additionalOffset.z"
    };

    [SetUp]
    public void SetUp()
    {
        DeleteTestProfile();
    }

    [TearDown]
    public void TearDown()
    {
        DeleteTestProfile();
    }

    [Test]
    public void PacketValidator_AcceptsMocapAndRejectsGarbage()
    {
        Assert.That(FacialMocapPacketValidator.IsValid("jawOpen-0.8|"), Is.True);
        Assert.That(FacialMocapPacketValidator.IsValid("head#0,0,0,0.1,0.2,0.3|"), Is.True);
        Assert.That(FacialMocapPacketValidator.IsValid("not-a-mocap-packet|"), Is.False);
        Assert.That(FacialMocapPacketValidator.IsValid("   "), Is.False);
    }

    [Test]
    public void LatestPacketBuffer_KeepsOnlyNewestFrame()
    {
        var buffer = new LatestMocapPacketBuffer();
        var first = new UdpMocapPacketFrame("jawOpen-0.1|", "127.0.0.1", "127.0.0.1", DateTime.UtcNow);
        var latest = new UdpMocapPacketFrame("jawOpen-0.9|", "127.0.0.1", "127.0.0.1", DateTime.UtcNow);

        Assert.That(buffer.Store(first), Is.False);
        Assert.That(buffer.Store(latest), Is.True);
        Assert.That(buffer.TryTake(out UdpMocapPacketFrame taken), Is.True);
        Assert.That(taken.Data, Is.EqualTo(latest.Data));
        Assert.That(buffer.TryTake(out _), Is.False);
    }

    [Test]
    public void RotationParser_UsesInvariantCultureAndRejectsMalformedValues()
    {
        Assert.That(FacialMocapRotationParser.TryParseEuler("6.0,-1.5,0.25", out Vector3 rotation), Is.True);
        Assert.That(rotation, Is.EqualTo(new Vector3(6f, -1.5f, 0.25f)));
        Assert.That(FacialMocapRotationParser.TryParseEuler("6,broken,0.25", out _), Is.False);
    }

    [Test]
    public void RotationParser_UsesHeadRotationNotPosition()
    {
        // 공식 명세 예시: 회전 X,Y,Z(도) 다음에 위치 X,Y,Z
        const string head = "-21.488958,-6.038993,-6.6019735,-0.030653415,-0.10287084,-0.6584072";

        Assert.That(FacialMocapRotationParser.TryParseEuler(head, out Vector3 rotation), Is.True);
        Assert.That(rotation, Is.EqualTo(new Vector3(-21.488958f, -6.038993f, -6.6019735f)));
    }

    [Test]
    public void BlendShapeParser_KeepsZeroToHundredScale()
    {
        // 1%가 100%로 튀던 회귀 방지
        Assert.That(FacialMocapBlendShapeParser.TryParse("eyeBlink_L-1", out string name, out float weight), Is.True);
        Assert.That(name, Is.EqualTo("eyeBlink_L"));
        Assert.That(weight, Is.EqualTo(1f));

        Assert.That(FacialMocapBlendShapeParser.TryParse("jawOpen-0.5", out _, out float fraction), Is.True);
        Assert.That(fraction, Is.EqualTo(0.5f));

        Assert.That(FacialMocapBlendShapeParser.TryParse("mouthSmile_R-150", out _, out float clamped), Is.True);
        Assert.That(clamped, Is.EqualTo(100f));
    }

    [Test]
    public void BlendShapeParser_RejectsRotationAndMalformedEntries()
    {
        Assert.That(FacialMocapBlendShapeParser.TryParse("rightEye#-6.0,2.4,0.25", out _, out _), Is.False);
        Assert.That(FacialMocapBlendShapeParser.TryParse("jawOpen-", out _, out _), Is.False);
        Assert.That(FacialMocapBlendShapeParser.TryParse("-34", out _, out _), Is.False);
        Assert.That(FacialMocapBlendShapeParser.TryParse("jawOpen-1,5", out _, out _), Is.False);
    }

    [Test]
    public void StreamingRequest_SendsOfficialCommandToRequestedEndpoint()
    {
        using (var listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
        using (var sender = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
        {
            listener.Client.ReceiveTimeout = 1000;
            int port = ((IPEndPoint)listener.Client.LocalEndPoint).Port;
            int senderPort = ((IPEndPoint)sender.Client.LocalEndPoint).Port;

            FacialMocapStreamingRequest.Send(sender, IPAddress.Loopback, port);

            var remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
            byte[] payload = listener.Receive(ref remoteEndPoint);
            Assert.That(
                Encoding.UTF8.GetString(payload),
                Is.EqualTo(FacialMocapStreamingRequest.Message));
            Assert.That(remoteEndPoint.Port, Is.EqualTo(senderPort));
        }
    }

    [TestCase("あ", "A")]
    [TestCase("い", "I")]
    [TestCase("う", "U")]
    [TestCase("え", "E")]
    [TestCase("お", "O")]
    [TestCase("ウィンク", "Blink_L")]
    [TestCase("ウィンク右", "Blink_R")]
    [TestCase("笑い", "Joy")]
    [TestCase("怒り", "Angry")]
    [TestCase("困る", "Sorrow")]
    public void ExpressionMapper_MapsSupportedNames(string source, string expected)
    {
        Assert.That(VmcExpressionNameMapper.TryMap(source, out string actual), Is.True);
        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void ExpressionMapper_RejectsUnsupportedNames()
    {
        Assert.That(VmcExpressionNameMapper.TryMap("未対応", out _), Is.False);
    }

    [Test]
    public void CalibrationStore_RoundTripsAllValues()
    {
        var expected = new FacialMocapCalibrationSettings(
            new Vector3(1.25f, -2.5f, 3.75f),
            new Vector3(-1f, 0.75f, 1.5f),
            6.5f,
            new Vector3(4f, 5f, 6f));

        FacialMocapCalibrationStore.Save(ProfileName, expected);

        Assert.That(FacialMocapCalibrationStore.TryLoad(ProfileName, out FacialMocapCalibrationSettings actual), Is.True);
        Assert.That(actual.CalibrationOffsetEuler, Is.EqualTo(expected.CalibrationOffsetEuler));
        Assert.That(actual.RotationMultiplier, Is.EqualTo(expected.RotationMultiplier));
        Assert.That(actual.HeadSensitivity, Is.EqualTo(expected.HeadSensitivity));
        Assert.That(actual.AdditionalOffset, Is.EqualTo(expected.AdditionalOffset));
    }

    [Test]
    public void CalibrationStore_RejectsPartialProfile()
    {
        var settings = new FacialMocapCalibrationSettings(
            Vector3.one,
            Vector3.one,
            5f,
            Vector3.zero);
        FacialMocapCalibrationStore.Save(ProfileName, settings);
        PlayerPrefs.DeleteKey(StoragePrefix + "additionalOffset.z");

        Assert.That(FacialMocapCalibrationStore.TryLoad(ProfileName, out _), Is.False);
    }

    // 실기기 측정(2026-12-10): 원본 Y를 반전하면 고개 좌우만 거울 방향이 되어 눈·위아래·기울이기와 어긋났다
    [Test]
    public void Animator_DefaultHeadRotation_FollowsPerformerSideWithoutYawFlip()
    {
        var gameObject = new GameObject("AnimatorDefaults");
        try
        {
            var animator = gameObject.AddComponent<iFacialMocapAnimator>();
            Assert.That(animator.rotationMultiplier, Is.EqualTo(Vector3.one));

            animator.rotationMultiplier = new Vector3(1f, -1f, 1f);
            animator.ResetCalibration();

            Assert.That(animator.rotationMultiplier, Is.EqualTo(Vector3.one));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    // 실기기 녹화(2026-12-11): 고개를 왼쪽으로 20도 돌리면 눈 원본 Y가 +9도 반대로 돌아 머리와 같은 부호 기준임을 확인했다
    [Test]
    public void Animator_DefaultEyeRotation_UsesSameSignAsHead()
    {
        var gameObject = new GameObject("AnimatorEyeDefaults");
        try
        {
            var animator = gameObject.AddComponent<iFacialMocapAnimator>();
            Assert.That(animator.eyeRotationMultiplier, Is.EqualTo(animator.rotationMultiplier));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    private static void DeleteTestProfile()
    {
        foreach (string key in CalibrationKeys)
            PlayerPrefs.DeleteKey(StoragePrefix + key);

        PlayerPrefs.Save();
    }
}
