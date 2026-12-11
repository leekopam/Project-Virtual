using System.Collections.Generic;
using UnityEngine;

// 립싱크 모음 비율(A·I·U·E·O) → iFacialMocap 입 표정 값(0~100), 그리고 iPhone 입 값과 섞는 비율.
// 엔진 객체 없이 계산만 해서 EditMode 테스트로 확인한다.
public static class LipSyncVowels
{
    // 모음 하나가 100%일 때의 입 모양. 이름은 iFacialMocap 체계이고 애니메이터가 모델 이름으로 바꾼다.
    private static readonly Dictionary<string, IReadOnlyDictionary<string, float>> VowelShapes =
        new Dictionary<string, IReadOnlyDictionary<string, float>>
        {
            ["A"] = new Dictionary<string, float> { ["jawOpen"] = 70f, ["mouthLowerDown_L"] = 30f, ["mouthLowerDown_R"] = 30f },
            ["I"] = new Dictionary<string, float> { ["jawOpen"] = 15f, ["mouthStretch_L"] = 60f, ["mouthStretch_R"] = 60f },
            ["U"] = new Dictionary<string, float> { ["jawOpen"] = 10f, ["mouthPucker"] = 75f, ["mouthFunnel"] = 30f },
            ["E"] = new Dictionary<string, float> { ["jawOpen"] = 35f, ["mouthStretch_L"] = 40f, ["mouthStretch_R"] = 40f },
            ["O"] = new Dictionary<string, float> { ["jawOpen"] = 45f, ["mouthFunnel"] = 70f },
        };

    // 립싱크 층이 다루는 표정 전체(소리가 없을 때 0으로 되돌리기 위해 항상 같은 키를 채운다)
    public static readonly IReadOnlyList<string> MouthNames = CollectMouthNames();

    // 결과 = Σ(모음 비율 × 모음 입 모양) × 음량(0~1). 모르는 음소(S 등)는 무시한다.
    public static void ToWeights(IReadOnlyDictionary<string, float> phonemeRatios, float volume, Dictionary<string, float> result)
    {
        result.Clear();
        foreach (string name in MouthNames) result[name] = 0f;
        if (phonemeRatios == null) return;

        float gain = Mathf.Clamp01(volume);
        foreach (KeyValuePair<string, float> ratio in phonemeRatios)
        {
            if (!VowelShapes.TryGetValue(ratio.Key, out IReadOnlyDictionary<string, float> shape)) continue;

            foreach (KeyValuePair<string, float> weight in shape)
                result[weight.Key] += weight.Value * Mathf.Clamp01(ratio.Value) * gain;
        }

        foreach (string name in MouthNames)
            result[name] = Mathf.Min(result[name], FacialMocapBlendShapeParser.MaxWeight);
    }

    public const float NoiseFloorVolume = 0.05f; // 이하 음량은 주변 소음으로 보고 립싱크를 쓰지 않는다
    public const float FullVoiceVolume = 0.3f;   // 이상이면 정해진 비율을 모두 쓴다

    // 얼굴 입력이 끊기면 립싱크만 쓰고, 받는 중이면 인스펙터에서 정한 비율만큼 섞는다.
    // faceTrackingWeight(0~1)는 끊김·재획득 때 서서히 바뀌므로 립싱크 비율도 순간 전환 없이 따라간다.
    // 말하지 않을 때는 0으로 내려 핫키 표정·iPhone 입 모양을 덮어쓰지 않는다.
    public static float LayerBlend(float faceTrackingWeight, float mixWhileReceiving, float volume)
    {
        float voice = Mathf.InverseLerp(NoiseFloorVolume, FullVoiceVolume, volume);
        return Mathf.Lerp(1f, Mathf.Clamp01(mixWhileReceiving), Mathf.Clamp01(faceTrackingWeight)) * voice;
    }

    private static List<string> CollectMouthNames()
    {
        var names = new List<string>();
        foreach (IReadOnlyDictionary<string, float> shape in VowelShapes.Values)
        foreach (string name in shape.Keys)
        {
            if (!names.Contains(name)) names.Add(name);
        }

        return names;
    }
}
