using NUnit.Framework;

public class VmcOscSenderTargetTests
{
    [Test]
    public void TryParseTarget_ReadsAddressAndPort()
    {
        Assert.That(VmcOscSender.TryParseTarget("127.0.0.1:39539", out string address, out int port), Is.True);
        Assert.That(address, Is.EqualTo("127.0.0.1"));
        Assert.That(port, Is.EqualTo(39539));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("127.0.0.1")]
    [TestCase(":39539")]
    [TestCase("127.0.0.1:")]
    [TestCase("127.0.0.1:0")]
    [TestCase("127.0.0.1:70000")]
    [TestCase("127.0.0.1:abc")]
    [TestCase("localhost:39539")]
    public void TryParseTarget_RejectsInvalid(string value)
    {
        Assert.That(VmcOscSender.TryParseTarget(value, out _, out _), Is.False);
    }
}
