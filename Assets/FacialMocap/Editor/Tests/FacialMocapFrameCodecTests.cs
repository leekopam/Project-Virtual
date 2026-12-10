using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class FacialMocapFrameCodecTests
{
    [Test]
    public void ArKitTable_Has52UniqueNamesAnd18SidedPairs()
    {
        Assert.That(FacialMocapArKitNames.Ordered.Count, Is.EqualTo(52));
        Assert.That(FacialMocapArKitNames.Ordered.Distinct().Count(), Is.EqualTo(52));

        int sidedCount = FacialMocapArKitNames.Ordered.Count(name => FacialMocapArKitNames.IsSided(name, out _, out _));
        Assert.That(sidedCount, Is.EqualTo(36));
        Assert.That(FacialMocapArKitNames.IsSided("jawLeft", out _, out _), Is.False);
    }

    [Test]
    public void WeightCount_MatchesArKitTable()
    {
        Assert.That(FacialMocapFrameCodec.WeightCount, Is.EqualTo(FacialMocapArKitNames.Ordered.Count));
    }

    [Test]
    public void AvatarNames_FollowArKitOrderForEachNaming()
    {
        var arKit = FacialMocapExpressionRemapper.AvatarNamesInArKitOrder(FacialMocapExpressionNaming.ArKit);
        var mmd = FacialMocapExpressionRemapper.AvatarNamesInArKitOrder(FacialMocapExpressionNaming.MmdPreset);
        int blinkLeft = IndexOf("eyeBlinkLeft");

        Assert.That(arKit[blinkLeft], Is.EqualTo("eyeBlinkLeft"));
        Assert.That(mmd.Count, Is.EqualTo(52));
        Assert.That(mmd[blinkLeft], Is.EqualTo("ウィンク"));
        Assert.That(mmd[IndexOf("eyeBlinkRight")], Is.EqualTo("ウィンク右"));
        Assert.That(mmd[IndexOf("jawOpen")], Is.EqualTo("あ"));
        Assert.That(mmd[IndexOf("cheekPuff")], Is.EqualTo("cheekPuff"));
    }

    [Test]
    public void RigApplier_CopiesFilteredFrameInArKitOrder()
    {
        var gameObject = new GameObject("FrameCopyTest");
        try
        {
            var applier = new FacialMocapRigApplier(null, gameObject.transform, null, null);
            var target = new FacialMocapRigAngles(new Vector3(0f, 15f, 0f), Vector3.zero, Vector3.zero);
            for (int frame = 0; frame < 240; frame++)
                applier.Apply(new System.Collections.Generic.Dictionary<string, float>(), target, 1f / 60f, new FacialMocapSmoothingSettings());

            var weights = new float[FacialMocapFrameCodec.WeightCount];
            weights[0] = 99f;
            FacialMocapRigAngles copied = applier.CopyFilteredFrame(FacialMocapArKitNames.Ordered, weights);

            // 메시가 없으면 표정 필터가 없으므로 0으로 채우고, 머리는 필터를 거친 최신 각도를 준다.
            Assert.That(weights[0], Is.EqualTo(0f));
            Assert.That(copied.Head.y, Is.EqualTo(15f).Within(0.1f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    [Test]
    public void RigApplier_WithFilterDisabled_AppliesRawAngleImmediately()
    {
        var gameObject = new GameObject("FilterBypassTest");
        try
        {
            var applier = new FacialMocapRigApplier(null, gameObject.transform, null, null);
            var target = new FacialMocapRigAngles(new Vector3(0f, 30f, 0f), Vector3.zero, Vector3.zero);
            var bypass = new FacialMocapSmoothingSettings { enableFilter = false };
            applier.Apply(new System.Collections.Generic.Dictionary<string, float>(), target, 1f / 60f, bypass);

            // 필터를 끄면 첫 프레임에 바로 목표 각도에 도달하고, 네트워크 복사 값도 같다.
            Assert.That(gameObject.transform.localEulerAngles.y, Is.EqualTo(30f).Within(0.01f));
            Assert.That(applier.CopyFilteredFrame(FacialMocapArKitNames.Ordered, new float[FacialMocapFrameCodec.WeightCount]).Head.y,
                Is.EqualTo(30f).Within(0.01f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(gameObject);
        }
    }

    private static int IndexOf(string arKitName)
    {
        for (int index = 0; index < FacialMocapArKitNames.Ordered.Count; index++)
            if (FacialMocapArKitNames.Ordered[index] == arKitName) return index;
        return -1;
    }

    [Test]
    public void FrameSize_Is70Bytes()
    {
        Assert.That(FacialMocapFrameCodec.FrameSize, Is.EqualTo(70));
    }

    [Test]
    public void RoundTrip_StaysWithinQuantizationStep()
    {
        var weights = new float[FacialMocapFrameCodec.WeightCount];
        for (int index = 0; index < weights.Length; index++)
            weights[index] = index * 100f / (weights.Length - 1);
        var angles = new FacialMocapRigAngles(new Vector3(-179.99f, 12.345f, 0f), new Vector3(1f, -2f, 3f), new Vector3(-25f, 35f, 0.004f));
        var frame = new byte[FacialMocapFrameCodec.FrameSize];

        FacialMocapFrameCodec.Encode(weights, angles, frame);
        var decoded = new float[FacialMocapFrameCodec.WeightCount];
        Assert.That(FacialMocapFrameCodec.TryDecode(frame, decoded, out FacialMocapRigAngles decodedAngles), Is.True);

        // 표정 한 단계는 100/255, 각도 한 단계는 0.01도이므로 오차는 그 절반 이하다.
        for (int index = 0; index < weights.Length; index++)
            Assert.That(decoded[index], Is.EqualTo(weights[index]).Within(100f / 255f / 2f + 1e-4f));
        AssertVector(decodedAngles.Head, angles.Head);
        AssertVector(decodedAngles.LeftEye, angles.LeftEye);
        AssertVector(decodedAngles.RightEye, angles.RightEye);
    }

    [Test]
    public void Encode_ClampsOutOfRangeValues()
    {
        var weights = new float[FacialMocapFrameCodec.WeightCount];
        weights[0] = 150f;
        weights[1] = -5f;
        var angles = new FacialMocapRigAngles(new Vector3(999f, -999f, 0f), Vector3.zero, Vector3.zero);
        var frame = new byte[FacialMocapFrameCodec.FrameSize];

        FacialMocapFrameCodec.Encode(weights, angles, frame);
        FacialMocapFrameCodec.TryDecode(frame, weights, out FacialMocapRigAngles decoded);

        Assert.That(weights[0], Is.EqualTo(100f));
        Assert.That(weights[1], Is.EqualTo(0f));
        Assert.That(decoded.Head.x, Is.EqualTo(327.67f).Within(1e-3f));
        Assert.That(decoded.Head.y, Is.EqualTo(-327.67f).Within(1e-3f));
    }

    [Test]
    public void Decode_RejectsWrongLengthFrame()
    {
        var weights = new float[FacialMocapFrameCodec.WeightCount];

        Assert.That(FacialMocapFrameCodec.TryDecode(new byte[69], weights, out _), Is.False);
        Assert.That(FacialMocapFrameCodec.TryDecode(null, weights, out _), Is.False);
        Assert.Throws<ArgumentException>(() => FacialMocapFrameCodec.TryDecode(new byte[70], new float[3], out _));
    }

    private static void AssertVector(Vector3 actual, Vector3 expected)
    {
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.0051f));
        Assert.That(actual.y, Is.EqualTo(expected.y).Within(0.0051f));
        Assert.That(actual.z, Is.EqualTo(expected.z).Within(0.0051f));
    }
}
