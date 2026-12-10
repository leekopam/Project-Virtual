using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

public class WebcamFacePacketTests
{
    [Test]
    public void Names_ConvertSidedAndSkipNeutral()
    {
        // MediaPipe는 본인 기준, iFacialMocap 패킷은 거울 기준이라 좌우가 바뀐다.
        Assert.That(WebcamFacePacket.ToFacialMocapName("eyeBlinkLeft"), Is.EqualTo("eyeBlink_R"));
        Assert.That(WebcamFacePacket.ToFacialMocapName("mouthSmileRight"), Is.EqualTo("mouthSmile_L"));
        Assert.That(WebcamFacePacket.ToFacialMocapName("jawLeft"), Is.EqualTo("jawLeft")); // 방향 이름은 쌍이 아니다
        Assert.That(WebcamFacePacket.ToFacialMocapName("jawOpen"), Is.EqualTo("jawOpen"));
        Assert.That(WebcamFacePacket.ToFacialMocapName("_neutral"), Is.Null);
    }

    [Test]
    public void AllArKitNames_ReachSameSideOnAvatarWithSceneDefaultSwap()
    {
        // main 씬 기본값(swapLeftRightEye 켬)으로 받으면 본인 왼쪽 표정이 아바타 왼쪽 표정으로 돌아온다.
        foreach (string arKit in FacialMocapArKitNames.Ordered)
        {
            string name = WebcamFacePacket.ToFacialMocapName(arKit);
            Assert.That(FacialMocapExpressionRemapper.Remap(name, true, FacialMocapExpressionNaming.ArKit), Is.EqualTo(arKit));
        }
    }

    [Test]
    public void Packet_KeepsFixedArKitOrderRegardlessOfInputOrder()
    {
        var forward = new Dictionary<string, float> { ["jawOpen"] = 0.2f, ["eyeBlinkLeft"] = 0.4f };
        var reversed = new Dictionary<string, float> { ["eyeBlinkLeft"] = 0.4f, ["jawOpen"] = 0.2f };

        string a = WebcamFacePacket.Build(forward, Vector3.zero, new StringBuilder());
        string b = WebcamFacePacket.Build(reversed, Vector3.zero, new StringBuilder());

        Assert.That(a, Is.EqualTo(b));
        string firstName = WebcamFacePacket.ToFacialMocapName(FacialMocapArKitNames.Ordered[0]);
        Assert.That(a, Does.StartWith(firstName + "-"));
    }

    [Test]
    public void HeadEuler_FollowsIFacialMocapSigns()
    {
        // 정면
        Assert.That(WebcamFacePacket.HeadEuler(Vector3.forward, Vector3.up).magnitude, Is.LessThan(1e-3f));

        // 본인 오른쪽(화면 왼쪽)으로 20도 돌림 → y +20
        Vector3 turned = Quaternion.AngleAxis(-20f, Vector3.up) * Vector3.forward; // x가 음수(화면 왼쪽)
        Assert.That(turned.x, Is.LessThan(0f));
        Assert.That(WebcamFacePacket.HeadEuler(turned, Vector3.up).y, Is.EqualTo(20f).Within(1e-3f));

        // 고개 숙임(앞 방향이 아래) → x +
        Vector3 down = new Vector3(0f, -Mathf.Sin(15f * Mathf.Deg2Rad), Mathf.Cos(15f * Mathf.Deg2Rad));
        Assert.That(WebcamFacePacket.HeadEuler(down, Vector3.up).x, Is.EqualTo(15f).Within(1e-3f));

        // 본인 왼쪽(화면 오른쪽)으로 기울임 → z +
        Vector3 tiltedUp = new Vector3(Mathf.Sin(10f * Mathf.Deg2Rad), Mathf.Cos(10f * Mathf.Deg2Rad), 0f);
        Assert.That(WebcamFacePacket.HeadEuler(Vector3.forward, tiltedUp).z, Is.EqualTo(10f).Within(1e-3f));
    }

    [Test]
    public void PluginMatrix_TurnToOwnRightIsPositiveYaw()
    {
        // MediaPipe 좌표에서 본인 오른쪽(화면 왼쪽)으로 20도 돈 얼굴 회전을 플러그인 방식(z 반전)으로 만든다.
        Matrix4x4 mediaPipe = Matrix4x4.Rotate(Quaternion.AngleAxis(-20f, Vector3.up));
        Matrix4x4 flipZ = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
        Matrix4x4 plugin = flipZ * mediaPipe * flipZ;

        Vector3 euler = WebcamFacePacket.HeadEulerFromPluginMatrix(plugin);

        Assert.That(euler.y, Is.EqualTo(20f).Within(1e-3f));
        Assert.That(euler.x, Is.EqualTo(0f).Within(1e-3f));
    }

    [Test]
    public void EyeEuler_GazeToOwnRightIsPositiveForBothEyes()
    {
        // 본인 오른쪽을 보면 오른쪽 눈은 바깥(Out), 왼쪽 눈은 안쪽(In)
        Assert.That(WebcamFacePacket.EyeEuler(0f, 0f, 0f, 1f, isOwnRightEye: true).y, Is.EqualTo(WebcamFacePacket.EyeLookDegrees));
        Assert.That(WebcamFacePacket.EyeEuler(0f, 0f, 1f, 0f, isOwnRightEye: false).y, Is.EqualTo(WebcamFacePacket.EyeLookDegrees));
        Assert.That(WebcamFacePacket.EyeEuler(0f, 1f, 0f, 0f, isOwnRightEye: true).x, Is.EqualTo(WebcamFacePacket.EyeLookDegrees));
    }

    [Test]
    public void Packet_ParsesThroughExistingPoseTracker()
    {
        var scores = new Dictionary<string, float>
        {
            ["_neutral"] = 0.9f, ["jawOpen"] = 0.5f, ["eyeBlinkLeft"] = 1f, ["eyeLookOutLeft"] = 1f,
        };
        string packet = WebcamFacePacket.Build(scores, new Vector3(5f, -20f, 3f), new StringBuilder());
        var tracker = new FacialMocapPoseTracker();

        tracker.ProcessPacket(packet, true, FacialMocapExpressionNaming.ArKit); // main 씬 기본값(좌우 교환 켬)

        Assert.That(packet, Does.Not.Contain("_neutral"));
        Assert.That(tracker.BlendShapes.Count, Is.EqualTo(FacialMocapArKitNames.Ordered.Count)); // 없는 값도 0으로 채운 52개
        Assert.That(tracker.BlendShapes["tongueOut"], Is.Zero);
        Assert.That(tracker.BlendShapes["jawOpen"], Is.EqualTo(50f));
        Assert.That(tracker.BlendShapes["eyeBlinkLeft"], Is.EqualTo(100f));
        Assert.That(tracker.HeadEuler.y, Is.EqualTo(-20f).Within(1e-3f));
        // 본인 왼쪽 눈이 바깥(본인 왼쪽)을 보면 leftEye의 y가 음수(머리와 같은 부호: 본인 오른쪽 +)
        Assert.That(tracker.LeftEyeEuler.y, Is.EqualTo(-WebcamFacePacket.EyeLookDegrees).Within(1e-3f));
    }
}
