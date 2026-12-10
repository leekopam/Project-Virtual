using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class FacialMocapSmoothingTests
{
    private const float FrameSeconds = 1f / 60f;
    private const float MinCutoffHz = 1.5f;
    private const float Beta = 0.02f;

    [Test]
    public void OneEuro_ReducesJitterOnStillInput()
    {
        var filter = new FacialMocapOneEuroFilter();
        var random = new System.Random(7);
        double rawVariance = 0d;
        double filteredVariance = 0d;
        const int SampleCount = 600;

        for (int index = 0; index < SampleCount; index++)
        {
            float noise = (float)(random.NextDouble() * 2d - 1d);
            float filtered = filter.Filter(10f + noise, FrameSeconds, MinCutoffHz, Beta);
            if (index < 60) continue;

            rawVariance += noise * noise;
            filteredVariance += (filtered - 10f) * (filtered - 10f);
        }

        Assert.That(filteredVariance, Is.LessThan(rawVariance * 0.25d));
    }

    [Test]
    public void OneEuro_HigherBetaFollowsFastMotionCloser()
    {
        float slowError = FinalErrorAfterRamp(beta: 0f);
        float fastError = FinalErrorAfterRamp(beta: 0.5f);

        Assert.That(fastError, Is.LessThan(slowError));
    }

    [Test]
    public void OneEuro_ResetStartsFromGivenValue()
    {
        var filter = new FacialMocapOneEuroFilter();
        filter.Reset(0f);

        float first = filter.Filter(30f, FrameSeconds, MinCutoffHz, Beta);

        Assert.That(first, Is.GreaterThan(0f).And.LessThan(30f));
    }

    [Test]
    public void OneEuro_IgnoresNonPositiveDeltaTime()
    {
        var filter = new FacialMocapOneEuroFilter();
        filter.Reset(5f);

        Assert.That(filter.Filter(50f, 0f, MinCutoffHz, Beta), Is.EqualTo(5f));
    }

    [Test]
    public void RigApplier_ReachesTargetAndReturnsToNeutral()
    {
        var root = new GameObject("RigApplierTest");
        try
        {
            Transform head = root.transform;
            head.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Quaternion neutral = head.localRotation;
            var applier = new FacialMocapRigApplier(null, head, null, null);
            var settings = new FacialMocapSmoothingSettings();
            var noWeights = new Dictionary<string, float>();

            var turned = new FacialMocapRigAngles(new Vector3(0f, 20f, 0f), Vector3.zero, Vector3.zero);
            ApplyFrames(applier, noWeights, turned, settings, 120);
            Assert.That(Quaternion.Angle(head.localRotation, neutral * Quaternion.Euler(0f, 20f, 0f)), Is.LessThan(0.5f));

            var rest = new FacialMocapRigAngles(Vector3.zero, Vector3.zero, Vector3.zero);
            ApplyFrames(applier, noWeights, rest, settings, 120);
            Assert.That(Quaternion.Angle(head.localRotation, neutral), Is.LessThan(0.5f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void RigApplier_FirstFrameDoesNotJumpToTarget()
    {
        var root = new GameObject("RigApplierJumpTest");
        try
        {
            var applier = new FacialMocapRigApplier(null, root.transform, null, null);
            var turned = new FacialMocapRigAngles(new Vector3(0f, 30f, 0f), Vector3.zero, Vector3.zero);

            applier.Apply(new Dictionary<string, float>(), turned, FrameSeconds, new FacialMocapSmoothingSettings());

            float turnedAngle = Quaternion.Angle(root.transform.localRotation, Quaternion.identity);
            Assert.That(turnedAngle, Is.GreaterThan(0f).And.LessThan(30f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void RigApplier_CrossingHalfTurnTakesShortPath()
    {
        var root = new GameObject("RigApplierWrapTest");
        try
        {
            var applier = new FacialMocapRigApplier(null, root.transform, null, null);
            var settings = new FacialMocapSmoothingSettings();
            var noWeights = new Dictionary<string, float>();
            ApplyFrames(applier, noWeights, new FacialMocapRigAngles(new Vector3(0f, 179f, 0f), Vector3.zero, Vector3.zero), settings, 240);

            // 179도에서 -179도로 넘어가면 2도만 움직여야 한다(358도 역회전 금지).
            Quaternion before = root.transform.localRotation;
            ApplyFrames(applier, noWeights, new FacialMocapRigAngles(new Vector3(0f, -179f, 0f), Vector3.zero, Vector3.zero), settings, 1);

            Assert.That(Quaternion.Angle(before, root.transform.localRotation), Is.LessThan(2.5f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void IdleBlink_ClosesEyesAfterFiltering()
    {
        var idleMotion = new FacialMocapIdleMotion(seed: 5);
        var filter = new FacialMocapOneEuroFilter();
        var settings = new FacialMocapSmoothingSettings();
        filter.Reset(0f);
        float peak = 0f;

        for (float time = 0f; time < 8f; time += FrameSeconds)
        {
            float weight = filter.Filter(idleMotion.AdvanceBlinkWeight(time), FrameSeconds, settings.minCutoffHz, settings.beta);
            peak = Mathf.Max(peak, weight);
        }

        // 기본 필터 설정을 거쳐도 눈이 거의 끝까지 감겨야 한다(반쯤 감김 회귀 방지).
        Assert.That(peak, Is.GreaterThan(90f));
    }

    [Test]
    public void RigApplier_CopyAppliedWeightsRejectsNull()
    {
        var applier = new FacialMocapRigApplier(null, null, null, null);

        Assert.Throws<ArgumentNullException>(() => applier.CopyAppliedWeights(null));
    }

    private static float FinalErrorAfterRamp(float beta)
    {
        var filter = new FacialMocapOneEuroFilter();
        filter.Reset(0f);
        float value = 0f;
        float filtered = 0f;
        for (int frame = 0; frame < 30; frame++)
        {
            value += 2f;
            filtered = filter.Filter(value, FrameSeconds, MinCutoffHz, beta);
        }

        return Mathf.Abs(value - filtered);
    }

    private static void ApplyFrames(
        FacialMocapRigApplier applier,
        IReadOnlyDictionary<string, float> weights,
        FacialMocapRigAngles angles,
        FacialMocapSmoothingSettings settings,
        int frameCount)
    {
        for (int frame = 0; frame < frameCount; frame++)
            applier.Apply(weights, angles, FrameSeconds, settings);
    }
}
