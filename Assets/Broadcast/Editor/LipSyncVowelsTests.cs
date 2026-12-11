using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class LipSyncVowelsTests
{
    private readonly Dictionary<string, float> result = new Dictionary<string, float>();

    [Test]
    public void FullA_OpensJawMost()
    {
        LipSyncVowels.ToWeights(new Dictionary<string, float> { ["A"] = 1f }, 1f, result);

        Assert.That(result["jawOpen"], Is.EqualTo(70f));
        Assert.That(result["mouthPucker"], Is.Zero);
    }

    [Test]
    public void EachVowelHasDistinctLeadingShape()
    {
        // 아이우에오가 서로 다른 입 모양으로 보이는지: 모음마다 가장 큰 표정이 다르거나 턱 벌림 크기가 다르다.
        var signatures = new HashSet<string>();
        foreach (string vowel in new[] { "A", "I", "U", "E", "O" })
        {
            LipSyncVowels.ToWeights(new Dictionary<string, float> { [vowel] = 1f }, 1f, result);
            string leading = "";
            float max = -1f;
            foreach (var weight in result)
            {
                if (weight.Value > max) { max = weight.Value; leading = weight.Key; }
            }

            signatures.Add($"{leading}:{Mathf.RoundToInt(result["jawOpen"])}");
        }

        Assert.That(signatures.Count, Is.EqualTo(5));
    }

    [Test]
    public void Silence_ClosesAllMouthShapesAndIgnoresUnknownPhoneme()
    {
        LipSyncVowels.ToWeights(new Dictionary<string, float> { ["A"] = 1f, ["S"] = 1f }, 0f, result);

        Assert.That(result.Keys, Is.EquivalentTo(LipSyncVowels.MouthNames));
        foreach (float weight in result.Values) Assert.That(weight, Is.Zero);
    }

    [Test]
    public void MixedVowels_AreClampedToMaxWeight()
    {
        LipSyncVowels.ToWeights(new Dictionary<string, float> { ["A"] = 1f, ["E"] = 1f, ["O"] = 1f }, 2f, result);

        Assert.That(result["jawOpen"], Is.EqualTo(FacialMocapBlendShapeParser.MaxWeight));
    }

    [Test]
    public void LayerBlend_UsesLipSyncFullyOnlyWhenIphoneStops()
    {
        const float voice = LipSyncVowels.FullVoiceVolume;
        Assert.That(LipSyncVowels.LayerBlend(0f, 0f, voice), Is.EqualTo(1f));
        Assert.That(LipSyncVowels.LayerBlend(1f, 0f, voice), Is.Zero);
        Assert.That(LipSyncVowels.LayerBlend(1f, 0.3f, voice), Is.EqualTo(0.3f));
        Assert.That(LipSyncVowels.LayerBlend(1f, 5f, voice), Is.EqualTo(1f));
    }

    [Test]
    public void LayerBlend_FollowsFaceWeightGraduallyDuringLossAndRecovery()
    {
        // 끊김·재획득 중간에는 립싱크 비율도 중간값이라 입 모양이 한 번에 바뀌지 않는다.
        const float voice = LipSyncVowels.FullVoiceVolume;
        Assert.That(LipSyncVowels.LayerBlend(0.5f, 0f, voice), Is.EqualTo(0.5f).Within(1e-4f));
        Assert.That(LipSyncVowels.LayerBlend(0.5f, 0.3f, voice), Is.EqualTo(0.65f).Within(1e-4f));
    }

    [Test]
    public void LayerBlend_SilenceLeavesHotkeyAndIphoneMouthAlone()
    {
        // 무음·소음 수준이면 층을 끄고, 그 사이는 음량에 따라 서서히 켠다.
        Assert.That(LipSyncVowels.LayerBlend(0f, 0f, 0f), Is.Zero);
        Assert.That(LipSyncVowels.LayerBlend(0f, 0f, LipSyncVowels.NoiseFloorVolume), Is.Zero);
        float half = (LipSyncVowels.NoiseFloorVolume + LipSyncVowels.FullVoiceVolume) * 0.5f;
        Assert.That(LipSyncVowels.LayerBlend(0f, 0f, half), Is.EqualTo(0.5f).Within(1e-4f));
    }

    [Test]
    public void MouthNames_AreKnownFacialMocapNames()
    {
        foreach (string name in LipSyncVowels.MouthNames)
        {
            string arKit = FacialMocapExpressionRemapper.Remap(name, false, FacialMocapExpressionNaming.ArKit);
            Assert.That(FacialMocapArKitNames.Ordered, Does.Contain(arKit), name);
        }
    }
}
