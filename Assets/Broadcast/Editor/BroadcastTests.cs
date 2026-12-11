using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class BroadcastTests
{
    [Test]
    public void BackgroundArgument_SelectsModeIgnoringCase()
    {
        var mode = BroadcastController.ReadBackgroundArgument(new[] { "app.exe", "-broadcast-background", "Transparent" }, BroadcastController.BackgroundMode.Skybox);
        Assert.That(mode, Is.EqualTo(BroadcastController.BackgroundMode.Transparent));
    }

    [Test]
    public void ApplyBackground_SetsCameraClearForEachMode()
    {
        var camera = new GameObject("배경 시험 카메라").AddComponent<Camera>();
        try
        {
            BroadcastController.ApplyBackground(camera, BroadcastController.BackgroundMode.SolidColor, BroadcastController.DefaultBackgroundColor);
            Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.SolidColor));
            Assert.That(camera.backgroundColor, Is.EqualTo(BroadcastController.DefaultBackgroundColor));

            BroadcastController.ApplyBackground(camera, BroadcastController.BackgroundMode.Transparent, BroadcastController.DefaultBackgroundColor);
            Assert.That(camera.backgroundColor.a, Is.EqualTo(0f));

            BroadcastController.ApplyBackground(camera, BroadcastController.BackgroundMode.Skybox, BroadcastController.DefaultBackgroundColor);
            Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.Skybox));
        }
        finally
        {
            Object.DestroyImmediate(camera.gameObject);
        }
    }

    [Test]
    public void BackgroundArgument_KeepsSceneSettingWhenMissingOrInvalid()
    {
        var keep = BroadcastController.BackgroundMode.SolidColor;
        Assert.That(BroadcastController.ReadBackgroundArgument(new[] { "app.exe" }, keep), Is.EqualTo(keep));
        Assert.That(BroadcastController.ReadBackgroundArgument(new[] { "app.exe", "-broadcast-background" }, keep), Is.EqualTo(keep));
        Assert.That(BroadcastController.ReadBackgroundArgument(new[] { "app.exe", "-broadcast-background", "glass" }, keep), Is.EqualTo(keep));
        Assert.That(BroadcastController.ReadBackgroundArgument(new[] { "app.exe", "-broadcast-background", "7" }, keep), Is.EqualTo(keep));
        Assert.That(BroadcastController.ReadBackgroundArgument(new[] { "app.exe", "-broadcast-background", "2" }, keep), Is.EqualTo(keep));
    }

    [Test]
    public void Hotkeys_MapThreeExpressionsAndThreeCameras()
    {
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.F2).Kind, Is.EqualTo(BroadcastHotkeyKind.Expression));
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.F2).Index, Is.EqualTo(1));
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.Alpha3).Kind, Is.EqualTo(BroadcastHotkeyKind.Camera));
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.Alpha3).Index, Is.EqualTo(2));
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.A).Kind, Is.EqualTo(BroadcastHotkeyKind.None));
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.F12).Kind, Is.EqualTo(BroadcastHotkeyKind.ToggleStats));

        var expressionIndices = BroadcastHotkeys.Keys.Select(BroadcastHotkeys.Resolve)
            .Where(h => h.Kind == BroadcastHotkeyKind.Expression).Select(h => h.Index).ToList();
        Assert.That(expressionIndices, Is.EquivalentTo(Enumerable.Range(0, BroadcastExpressionPresets.All.Count)));
    }

    [Test]
    public void NextExpression_SwitchesTogglesAndClears()
    {
        var f1 = BroadcastHotkeys.Resolve(KeyCode.F1);
        var f2 = BroadcastHotkeys.Resolve(KeyCode.F2);
        var clear = BroadcastHotkeys.Resolve(KeyCode.F4);
        var camera = BroadcastHotkeys.Resolve(KeyCode.Alpha1);

        int state = BroadcastHotkeys.NextExpression(BroadcastHotkeys.NoExpression, f1);
        Assert.That(state, Is.EqualTo(0));
        Assert.That(state = BroadcastHotkeys.NextExpression(state, f2), Is.EqualTo(1));
        Assert.That(BroadcastHotkeys.NextExpression(state, camera), Is.EqualTo(1));
        Assert.That(BroadcastHotkeys.NextExpression(state, f2), Is.EqualTo(BroadcastHotkeys.NoExpression));
        Assert.That(BroadcastHotkeys.NextExpression(state, clear), Is.EqualTo(BroadcastHotkeys.NoExpression));
    }

    [Test]
    public void ExpressionLayers_BlendInOrderAndMapToAvatarNames()
    {
        var layers = new FacialMocapExpressionLayers();
        layers.Set(FacialMocapExpressionLayers.ReactionLayer, new Dictionary<string, float> { ["jawOpen"] = 20f }, 1f);
        layers.Set(FacialMocapExpressionLayers.HotkeyLayer, new Dictionary<string, float> { ["mouthSmile_L"] = 100f, ["jawOpen"] = 80f }, 0.5f);
        var targets = new Dictionary<string, float> { ["mouthSmileLeft"] = 20f, ["jawOpen"] = 0f };

        layers.ApplyTo(targets, FacialMocapExpressionNaming.ArKit);

        Assert.That(targets["mouthSmileLeft"], Is.EqualTo(60f).Within(1e-4f));
        Assert.That(targets["jawOpen"], Is.EqualTo(20f).Within(1e-4f)); // 나중에 설정했어도 핫키 층은 반응 층보다 먼저 섞인다(고정 순서)
    }

    [Test]
    public void ExpressionLayers_ZeroBlendKeepsLayerKeysAtCurrentOrZero()
    {
        var layers = new FacialMocapExpressionLayers();
        layers.Set(FacialMocapExpressionLayers.HotkeyLayer, new Dictionary<string, float> { ["jawOpen"] = 100f }, 1f);
        layers.SetBlend(FacialMocapExpressionLayers.HotkeyLayer, 0f);
        var targets = new Dictionary<string, float> { ["jawOpen"] = 10f };

        layers.ApplyTo(targets, FacialMocapExpressionNaming.ArKit);

        Assert.That(targets["jawOpen"], Is.EqualTo(10f));

        // 입력이 없어 목표가 비어 있어도 층 표정은 0으로 남아 마지막 값이 메시·송신 값에 남지 않는다.
        var emptyTargets = new Dictionary<string, float>();
        layers.ApplyTo(emptyTargets, FacialMocapExpressionNaming.ArKit);
        Assert.That(emptyTargets["jawOpen"], Is.Zero);
    }

    [Test]
    public void Presets_UseOnlyKnownFacialMocapNames()
    {
        foreach (var preset in BroadcastExpressionPresets.All)
        foreach (string name in preset.Weights.Keys)
        {
            string arKit = FacialMocapExpressionRemapper.Remap(name, false, FacialMocapExpressionNaming.ArKit);
            Assert.That(FacialMocapArKitNames.Ordered, Does.Contain(arKit), $"{preset.Label}: {name}");
        }
    }

    [Test]
    public void 상태_표시는_송출_화면에_섞이지_않도록_기본으로_꺼져_있다()
    {
        var go = new GameObject("BroadcastControllerTest");
        try
        {
            Assert.That(go.AddComponent<BroadcastController>().showStats, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
