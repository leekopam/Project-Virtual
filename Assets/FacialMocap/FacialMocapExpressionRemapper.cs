using System.Collections.Generic;

// 아바타 얼굴 메시가 쓰는 표정 이름 체계
public enum FacialMocapExpressionNaming
{
    // MMD 일본어 표정(あ, ウィンク 등). 기존 MMD 변환 모델용
    MmdPreset,

    // ARKit 52개 표정 이름(eyeBlinkLeft 등). Perfect Sync VRM용
    ArKit,
}

// iFacialMocap 표정명을 아바타 표정명으로 변환한다. 변환 결과는 모두 미리 만든 표의 문자열이라 패킷마다 새 문자열을 만들지 않는다.
public static class FacialMocapExpressionRemapper
{
    private const string LeftSuffix = "_L";
    private const string RightSuffix = "_R";

    // iFacialMocap이 보내는 ARKit 52개 표정 중 좌우가 나뉜 18종의 앞부분(나머지 16종은 이름이 그대로 같다).
    private static readonly string[] SidedBaseNames =
    {
        "eyeBlink", "eyeLookDown", "eyeLookIn", "eyeLookOut", "eyeLookUp", "eyeSquint", "eyeWide",
        "mouthSmile", "mouthFrown", "mouthDimple", "mouthStretch", "mouthPress", "mouthLowerDown", "mouthUpperUp",
        "browDown", "browOuterUp", "cheekSquint", "noseSneer",
    };

    private static readonly IReadOnlyDictionary<string, string> MmdPresetNames =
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

    // eyeBlink_L → eyeBlinkLeft
    private static readonly IReadOnlyDictionary<string, string> ArKitNames = BuildSidedTable(
        (baseName, isLeft) => baseName + (isLeft ? "Left" : "Right"));

    // 좌우 교환 모드에서 반대쪽 이름으로 바꾸는 표(eyeBlink_L ↔ eyeBlink_R)
    private static readonly IReadOnlyDictionary<string, string> MirroredNames = BuildSidedTable(
        (baseName, isLeft) => baseName + (isLeft ? RightSuffix : LeftSuffix));

    public static string Remap(
        string key,
        bool swapLeftRightEye,
        FacialMocapExpressionNaming naming = FacialMocapExpressionNaming.MmdPreset)
    {
        if (swapLeftRightEye && MirroredNames.TryGetValue(key, out string mirrored))
            key = mirrored;

        IReadOnlyDictionary<string, string> names = naming == FacialMocapExpressionNaming.ArKit
            ? ArKitNames
            : MmdPresetNames;
        return names.TryGetValue(key, out string avatarName) ? avatarName : key;
    }

    private static Dictionary<string, string> BuildSidedTable(System.Func<string, bool, string> convert)
    {
        var table = new Dictionary<string, string>();
        foreach (string baseName in SidedBaseNames)
        {
            table.Add(baseName + LeftSuffix, convert(baseName, true));
            table.Add(baseName + RightSuffix, convert(baseName, false));
        }

        return table;
    }
}
