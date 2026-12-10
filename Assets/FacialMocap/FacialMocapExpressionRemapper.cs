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
        (baseName, isLeft) => baseName + (isLeft ? FacialMocapArKitNames.LeftSuffix : FacialMocapArKitNames.RightSuffix));

    // 좌우 교환 모드에서 반대쪽 이름으로 바꾸는 표(eyeBlink_L ↔ eyeBlink_R)
    private static readonly IReadOnlyDictionary<string, string> MirroredNames = BuildSidedTable(
        (baseName, isLeft) => baseName + (isLeft ? RightSuffix : LeftSuffix));

    // ARKit 고정 순서 표의 각 표정을 아바타 이름으로 바꾼 목록(전송 프레임 ↔ 아바타 표정 연결용). 좌우 교환은 송신 쪽에서 이미 끝난 값이라 적용하지 않는다.
    public static IReadOnlyList<string> AvatarNamesInArKitOrder(FacialMocapExpressionNaming naming)
    {
        return naming == FacialMocapExpressionNaming.ArKit ? FacialMocapArKitNames.Ordered : MmdNamesInArKitOrder;
    }

    private static readonly IReadOnlyList<string> MmdNamesInArKitOrder = BuildMmdNamesInArKitOrder();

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

    private static string[] BuildMmdNamesInArKitOrder()
    {
        var names = new string[FacialMocapArKitNames.Ordered.Count];
        for (int index = 0; index < names.Length; index++)
        {
            string arKitName = FacialMocapArKitNames.Ordered[index];
            string facialMocapName = FacialMocapArKitNames.IsSided(arKitName, out string baseName, out bool isLeft)
                ? baseName + (isLeft ? LeftSuffix : RightSuffix)
                : arKitName;
            names[index] = Remap(facialMocapName, false);
        }

        return names;
    }

    // iFacialMocap은 좌우 표정을 "_L/_R"로 보낸다(eyeBlink_L). ARKit 고정 순서 표의 좌우 18쌍에서 만든다.
    private static Dictionary<string, string> BuildSidedTable(System.Func<string, bool, string> convert)
    {
        var table = new Dictionary<string, string>();
        foreach (string arKitName in FacialMocapArKitNames.Ordered)
        {
            if (!FacialMocapArKitNames.IsSided(arKitName, out string baseName, out bool isLeft)) continue;

            table.Add(baseName + (isLeft ? LeftSuffix : RightSuffix), convert(baseName, isLeft));
        }

        return table;
    }
}
