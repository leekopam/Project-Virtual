using System.Collections.Generic;
using UnityEngine;

// 추적 표정 위에 덧씌우는 표정 층(핫키 표정, 립싱크, 소품 반응). 층마다 혼합 비율(0~1)을 두고 정해진 순서로 섞는다.
// 키는 iFacialMocap 이름(mouthSmile_L 등)이고, 적용할 때 아바타 표정 이름으로 바꾼다.
// 애니메이터가 필터 전에 적용하므로 호스트가 보내는 최종값과 원격 화면에도 같은 결과가 나온다.
public sealed class FacialMocapExpressionLayers
{
    public const string HotkeyLayer = "hotkey";
    public const string LipSyncLayer = "lipsync";
    public const string ReactionLayer = "reaction";

    // 뒤에 있을수록 나중에 섞여 우선한다. 누른 순서와 상관없이 소품 반응이 핫키 표정보다 앞서 보이게 고정한다.
    private static readonly string[] FixedOrder = { HotkeyLayer, LipSyncLayer, ReactionLayer };

    private sealed class Layer
    {
        public readonly Dictionary<string, float> Weights = new Dictionary<string, float>();
        public float Blend;
    }

    private readonly List<string> order = new List<string>(FixedOrder);
    private readonly Dictionary<string, Layer> layers = new Dictionary<string, Layer>();

    // 층의 표정 값(0~100)과 혼합 비율을 바꾼다. 고정 순서에 없는 이름이면 맨 뒤에 추가한다.
    public void Set(string layerName, IReadOnlyDictionary<string, float> weights, float blend)
    {
        Layer layer = GetOrAdd(layerName);
        layer.Weights.Clear();
        foreach (KeyValuePair<string, float> weight in weights)
            layer.Weights[weight.Key] = Mathf.Clamp(weight.Value, 0f, FacialMocapBlendShapeParser.MaxWeight);
        layer.Blend = Mathf.Clamp01(blend);
    }

    // 표정 값은 그대로 두고 혼합 비율만 바꾼다(페이드용). 없는 층이면 무시한다.
    public void SetBlend(string layerName, float blend)
    {
        if (layers.TryGetValue(layerName, out Layer layer))
            layer.Blend = Mathf.Clamp01(blend);
    }

    public float BlendOf(string layerName)
    {
        return layers.TryGetValue(layerName, out Layer layer) ? layer.Blend : 0f;
    }

    // 목표 표정(아바타 이름 기준)에 층을 차례로 섞는다: 결과 = 기존 + (층 값 - 기존) * 혼합 비율
    // 층이 다루는 표정은 혼합 비율이 0이어도 목표에 남긴다(없으면 0). 목표에서 빠지면 적용기가 마지막 값을 그대로 둬서 표정이 남는다.
    public void ApplyTo(Dictionary<string, float> avatarTargets, FacialMocapExpressionNaming naming)
    {
        foreach (string layerName in order)
        {
            if (!layers.TryGetValue(layerName, out Layer layer)) continue;

            foreach (KeyValuePair<string, float> weight in layer.Weights)
            {
                string avatarName = FacialMocapExpressionRemapper.Remap(weight.Key, false, naming);
                avatarTargets.TryGetValue(avatarName, out float current);
                avatarTargets[avatarName] = Mathf.Lerp(current, weight.Value, layer.Blend);
            }
        }
    }

    private Layer GetOrAdd(string layerName)
    {
        if (layers.TryGetValue(layerName, out Layer layer)) return layer;

        layer = new Layer();
        layers[layerName] = layer;
        if (!order.Contains(layerName)) order.Add(layerName);
        return layer;
    }
}
