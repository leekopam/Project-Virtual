using NUnit.Framework;

public class VmcExpressionNameMapperTests
{
    [TestCase("あ", "A")]
    [TestCase("ウィンク右", "Blink_R")]
    [TestCase("jawOpen", "A")]
    [TestCase("eyeBlinkLeft", "Blink_L")]
    [TestCase("eyeBlinkRight", "Blink_R")]
    [TestCase("mouthSmileLeft", "Joy")]
    public void TryMap_MapsMmdAndArKitNamesToVrmPresets(string source, string expected)
    {
        Assert.That(VmcExpressionNameMapper.TryMap(source, out string vmcName), Is.True);
        Assert.That(vmcName, Is.EqualTo(expected));
    }

    [Test]
    public void TryMap_SkipsRightHalfOfMergedArKitExpression()
    {
        Assert.That(VmcExpressionNameMapper.TryMap("mouthSmileRight", out _), Is.False);
    }
}
