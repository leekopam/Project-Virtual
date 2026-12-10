using NUnit.Framework;
using UnityEngine;

public class AvatarInteractionTests
{
    [Test]
    public void Throw_ReactsOnlyAfterHitForHalfToOneSecond()
    {
        AvatarInteractionSpec spec = AvatarInteractions.Get(AvatarInteractionKind.Throw);

        AvatarInteractionState inFlight = AvatarInteractions.Evaluate(spec, spec.PropSeconds * 0.5f);
        Assert.That(inFlight.IsActive, Is.True);
        Assert.That(inFlight.PropProgress, Is.EqualTo(0.5f).Within(1e-4f));
        Assert.That(inFlight.ReactionBlend, Is.Zero);

        Assert.That(spec.ReactionStart, Is.EqualTo(spec.PropSeconds)); // 맞는 순간 반응한다
        Assert.That(spec.ReactionSeconds, Is.InRange(0.5f, 1f));
        float peak = AvatarInteractions.Evaluate(spec, spec.ReactionStart + spec.ReactionSeconds * 0.5f).ReactionBlend;
        Assert.That(peak, Is.EqualTo(1f));
    }

    [Test]
    public void Reaction_RampsInAndOutThenEnds()
    {
        AvatarInteractionSpec spec = AvatarInteractions.Get(AvatarInteractionKind.Pet);

        float rampIn = AvatarInteractions.Evaluate(spec, spec.ReactionStart + AvatarInteractions.ReactionRampInSeconds * 0.5f).ReactionBlend;
        float rampOut = AvatarInteractions.Evaluate(spec, spec.ReactionStart + spec.ReactionSeconds - AvatarInteractions.ReactionRampOutSeconds * 0.5f).ReactionBlend;
        AvatarInteractionState after = AvatarInteractions.Evaluate(spec, spec.TotalSeconds + 0.01f);

        Assert.That(rampIn, Is.EqualTo(0.5f).Within(1e-3f));
        Assert.That(rampOut, Is.EqualTo(0.5f).Within(1e-3f));
        Assert.That(after.IsActive, Is.False);
        Assert.That(after.ReactionBlend, Is.Zero);
    }

    [Test]
    public void InteractionHotkeys_TriggerThrowAndPet()
    {
        Assert.That(BroadcastHotkeys.Resolve(KeyCode.T).Kind, Is.EqualTo(BroadcastHotkeyKind.Interaction));
        Assert.That((AvatarInteractionKind)BroadcastHotkeys.Resolve(KeyCode.T).Index, Is.EqualTo(AvatarInteractionKind.Throw));
        Assert.That((AvatarInteractionKind)BroadcastHotkeys.Resolve(KeyCode.Y).Index, Is.EqualTo(AvatarInteractionKind.Pet));
    }

    [Test]
    public void ReactionWeights_UseOnlyKnownFacialMocapNames()
    {
        foreach (AvatarInteractionKind kind in System.Enum.GetValues(typeof(AvatarInteractionKind)))
        foreach (string name in AvatarInteractions.Get(kind).ReactionWeights.Keys)
        {
            string arKit = FacialMocapExpressionRemapper.Remap(name, false, FacialMocapExpressionNaming.ArKit);
            Assert.That(FacialMocapArKitNames.Ordered, Does.Contain(arKit), $"{kind}: {name}");
        }
    }

    [Test]
    public void Player_PlayAppliesReactionLayerToAnimator()
    {
        var root = new GameObject("InteractionTest");
        var head = new GameObject("Head").transform;
        try
        {
            head.SetParent(root.transform);
            var animator = root.AddComponent<iFacialMocapAnimator>();
            animator.enabled = false;
            var player = root.AddComponent<AvatarInteractionPlayer>();
            player.animator = animator;
            player.headBone = head;

            player.Play(AvatarInteractionKind.Throw);

            Assert.That(player.IsPlaying, Is.True);
            Assert.That(player.PlayCount, Is.EqualTo(1));
            Assert.That(animator.ExpressionLayers.BlendOf(FacialMocapExpressionLayers.ReactionLayer), Is.Zero); // 맞기 전에는 반응 없음

            player.Stop();
            Assert.That(player.IsPlaying, Is.False);
            Assert.That(GameObject.Find("InteractionBall"), Is.Null); // 소품이 씬에 남지 않는다
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
