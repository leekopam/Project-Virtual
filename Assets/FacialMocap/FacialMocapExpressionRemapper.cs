using System.Collections.Generic;

// iFacialMocap 표정명을 VRM 프리셋 표정명으로 변환한다. 아바타 교체 시 이 표를 조정한다.
public static class FacialMocapExpressionRemapper
{
    private static readonly IReadOnlyDictionary<string, string> PresetNames =
        new Dictionary<string, string>
        {
            ["jawOpen"] = "あ",
            ["mouthLowerDown_L"] = "い",
            ["mouthLowerDown_R"] = "い",
            ["mouthFunnel"] = "う",
            ["mouthPucker"] = "お",
            ["mouthUpperUp_L"] = "え",
            ["mouthUpperUp_R"] = "え",
            ["eyeBlink_L"] = "ウィンク",
            ["eyeBlink_R"] = "ウィンク右",
            ["mouthSmile_L"] = "笑い",
            ["mouthSmile_R"] = "笑い",
            ["browDown_L"] = "怒り",
            ["browDown_R"] = "怒り",
            ["browInnerUp"] = "困る",
        };

    // 좌우 교환 모드에서 미리 바꿔 치는 표정명 쌍
    private static readonly IReadOnlyDictionary<string, string> SwappableNames =
        new Dictionary<string, string>
        {
            ["eyeBlink_L"] = "eyeBlink_R",
            ["eyeBlink_R"] = "eyeBlink_L",
            ["eyeSquint_L"] = "eyeSquint_R",
            ["eyeSquint_R"] = "eyeSquint_L",
            ["browDown_L"] = "browDown_R",
            ["browDown_R"] = "browDown_L",
        };

    public static string Remap(string key, bool swapLeftRightEye)
    {
        if (swapLeftRightEye && SwappableNames.TryGetValue(key, out string swapped))
            key = swapped;

        return PresetNames.TryGetValue(key, out string presetName) ? presetName : key;
    }
}
