// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using GameMode = Fusion.GameMode;
using NUnit.Framework;

public class FacialMocapNetworkSessionTests
{
    // 시청 클라이언트도 VRM 런타임(표정·눈 덮어쓰기) 뒤에 받은 값을 적용해야 한다.
    [Test]
    public void NetworkAvatarAppliesAfterVrmRuntime()
    {
        int OrderOf(System.Type type) =>
            ((UnityEngine.DefaultExecutionOrder)System.Attribute.GetCustomAttribute(type, typeof(UnityEngine.DefaultExecutionOrder)))?.order ?? 0;
        Assert.Greater(OrderOf(typeof(FacialMocapNetworkAvatar)), OrderOf(typeof(UniVRM10.Vrm10Instance)));
    }

    [Test]
    public void ResolveMode_UsesClientArgument()
    {
        var arguments = new[] { "NetworkSmoke.exe", "-fusion-mode", "Client" };

        Assert.That(FacialMocapNetworkSession.ResolveMode(arguments, GameMode.Host), Is.EqualTo(GameMode.Client));
    }

    [Test]
    public void ResolveMode_FallsBackWithoutValue()
    {
        Assert.That(FacialMocapNetworkSession.ResolveMode(new[] { "app.exe" }, GameMode.Host), Is.EqualTo(GameMode.Host));
        Assert.That(FacialMocapNetworkSession.ResolveMode(new[] { "app.exe", "-fusion-mode" }, GameMode.Client), Is.EqualTo(GameMode.Client));
        Assert.That(FacialMocapNetworkSession.ResolveMode(null, GameMode.Host), Is.EqualTo(GameMode.Host));
    }

    [Test]
    public void IsLiveSourceRequested_OnlyForLiveValue()
    {
        Assert.That(FacialMocapNetworkSession.IsLiveSourceRequested(new[] { "app.exe", "-mocap-source", "LIVE" }), Is.True);
        Assert.That(FacialMocapNetworkSession.IsLiveSourceRequested(new[] { "app.exe", "-mocap-source", "replay" }), Is.False);
        Assert.That(FacialMocapNetworkSession.IsLiveSourceRequested(new[] { "app.exe" }), Is.False);
    }
}
#endif
