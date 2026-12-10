using System.Collections.Generic;

// 핫키 표정 3개. 값은 iFacialMocap 이름 기준 0~100이고, 모델 표정 이름으로는 애니메이터가 바꾼다.
public static class BroadcastExpressionPresets
{
    public sealed class Preset
    {
        public readonly string Label;
        public readonly IReadOnlyDictionary<string, float> Weights;

        public Preset(string label, IReadOnlyDictionary<string, float> weights)
        {
            Label = label;
            Weights = weights;
        }
    }

    public static readonly IReadOnlyList<Preset> All = new[]
    {
        new Preset("웃음", new Dictionary<string, float>
        {
            ["mouthSmile_L"] = 90f, ["mouthSmile_R"] = 90f,
            ["eyeSquint_L"] = 45f, ["eyeSquint_R"] = 45f,
            ["cheekSquint_L"] = 40f, ["cheekSquint_R"] = 40f,
        }),
        new Preset("놀람", new Dictionary<string, float>
        {
            ["eyeWide_L"] = 90f, ["eyeWide_R"] = 90f,
            ["browInnerUp"] = 80f, ["browOuterUp_L"] = 70f, ["browOuterUp_R"] = 70f,
            ["jawOpen"] = 35f, ["mouthFunnel"] = 30f,
        }),
        new Preset("화남", new Dictionary<string, float>
        {
            ["browDown_L"] = 90f, ["browDown_R"] = 90f,
            ["mouthFrown_L"] = 60f, ["mouthFrown_R"] = 60f,
            ["noseSneer_L"] = 40f, ["noseSneer_R"] = 40f,
        }),
    };
}
