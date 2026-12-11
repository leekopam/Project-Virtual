using System.Linq;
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

        Assert.That(spec.ReactionStart, Is.EqualTo(spec.PropSeconds)); // 첫 소품이 맞는 순간 반응한다
        float afterLastHit = spec.ReactionStart + spec.ReactionSeconds - (spec.LastPropStart + spec.PropSeconds);
        Assert.That(afterLastHit, Is.InRange(0.5f, 1f)); // 마지막 소품이 맞은 뒤 0.5~1초 더 놀란다
        float peak = AvatarInteractions.Evaluate(spec, spec.ReactionStart + spec.ReactionSeconds * 0.5f).ReactionBlend;
        Assert.That(peak, Is.EqualTo(1f));
    }

    [Test]
    public void Throw_LaunchesSeveralPropsInTurnWithoutReactionReset()
    {
        AvatarInteractionSpec spec = AvatarInteractions.Get(AvatarInteractionKind.Throw);
        int last = spec.PropCount - 1;

        Assert.That(spec.PropCount, Is.GreaterThanOrEqualTo(3));
        Assert.That(AvatarInteractions.PropProgress(spec, 1, spec.PropInterval * 0.5f), Is.Zero); // 두 번째는 아직 출발 전
        Assert.That(AvatarInteractions.PropProgress(spec, last, spec.LastPropStart + spec.PropSeconds), Is.EqualTo(1f).Within(1e-4f));
        // 첫 소품이 맞은 뒤부터 마지막 소품이 맞을 때까지 놀란 표정이 끊기지 않는다
        for (int i = 0; i <= last; i++)
        {
            float hitTime = i * spec.PropInterval + spec.PropSeconds + AvatarInteractions.ReactionRampInSeconds;
            Assert.That(AvatarInteractions.Evaluate(spec, hitTime).ReactionBlend, Is.EqualTo(1f).Within(1e-4f), $"{i}번째 맞는 시점");
        }
        Assert.That(AvatarInteractions.Evaluate(spec, spec.TotalSeconds - 0.01f).IsActive, Is.True);
    }

    [Test]
    public void PickProps_SameSeedGivesSameOrderWithoutAdjacentRepeat()
    {
        const int catalogSize = 8;
        bool anyDifferent = false;
        int[] first = AvatarInteractions.PickProps(0, 4, catalogSize);
        for (int seed = 0; seed < 64; seed++)
        {
            int[] picks = AvatarInteractions.PickProps(seed, 4, catalogSize);
            Assert.That(AvatarInteractions.PickProps(seed, 4, catalogSize), Is.EqualTo(picks)); // 호스트·원격이 같은 순서
            Assert.That(picks, Is.All.InRange(0, catalogSize - 1));
            for (int i = 1; i < picks.Length; i++) Assert.That(picks[i], Is.Not.EqualTo(picks[i - 1]), $"seed {seed}");
            anyDifferent |= !picks.SequenceEqual(first);
        }

        Assert.That(anyDifferent, Is.True); // 순번마다 다른 소품 조합이 나온다
        Assert.That(AvatarInteractions.PickProps(5, 4, 0), Is.Empty);           // 모델이 없으면 고르지 않는다
        Assert.That(AvatarInteractions.PickProps(5, 3, 1), Is.EqualTo(new[] { 0, 0, 0 }));
    }

    [Test]
    public void PropCatalog_LoadsEightFoodModelsWithUnlitTexture()
    {
        GameObject[] catalog = AvatarInteractionPlayer.PropCatalog();
        Material material = AvatarInteractionPlayer.PropMaterial();

        Assert.That(catalog.Length, Is.EqualTo(8));
        foreach (GameObject model in catalog)
            Assert.That(model.GetComponentsInChildren<Renderer>(), Is.Not.Empty, model.name);
        Assert.That(material, Is.Not.Null);
        Assert.That(material.shader.name, Is.EqualTo("Unlit/Texture")); // 역광에서도 어둡지 않게 조명 없이 색을 그대로 보인다
        Assert.That(material.mainTexture, Is.Not.Null);
    }

    [Test]
    public void KnockCurve_PeaksRightAfterHitAndSettlesWithinHalfSecond()
    {
        Assert.That(AvatarInteractions.KnockCurve(-0.1f), Is.EqualTo(0f));
        Assert.That(AvatarInteractions.KnockCurve(0f), Is.EqualTo(0f));
        Assert.That(AvatarInteractions.KnockCurve(AvatarInteractions.KnockPeakSeconds), Is.EqualTo(1f).Within(1e-4f));
        Assert.That(AvatarInteractions.KnockCurve(0.5f), Is.LessThan(0.02f));
    }

    [Test]
    public void HeadKnock_PushesHeadBackAndAwayFromHitSideThenReturns()
    {
        AvatarInteractionSpec spec = AvatarInteractions.Get(AvatarInteractionKind.Throw);
        float firstHit = AvatarInteractions.HitTime(spec, 0);
        float lastHit = AvatarInteractions.HitTime(spec, spec.PropCount - 1);

        Assert.That(AvatarInteractions.HeadKnock(spec, 0, firstHit - 0.01f), Is.EqualTo(Vector3.zero));

        // 시드 0의 첫 소품은 오른쪽(1)에서 온다: 고개가 뒤로 젖혀지고 왼쪽으로 돌며 왼쪽으로 갸웃한다.
        Vector3 hitFromRight = AvatarInteractions.HeadKnock(spec, 0, firstHit + AvatarInteractions.KnockPeakSeconds);
        Assert.That(AvatarInteractions.ThrowSide(0, 0), Is.EqualTo(1f));
        Assert.That(hitFromRight.x, Is.LessThan(-5f));
        Assert.That(hitFromRight.y, Is.LessThan(-3f));
        Assert.That(hitFromRight.z, Is.GreaterThan(3f));

        Vector3 hitFromLeft = AvatarInteractions.HeadKnock(spec, 1, firstHit + AvatarInteractions.KnockPeakSeconds);
        Assert.That(hitFromLeft.y, Is.EqualTo(-hitFromRight.y).Within(1e-4f));

        Vector3 settled = AvatarInteractions.HeadKnock(spec, 0, lastHit + 0.6f);
        Assert.That(settled.magnitude, Is.LessThan(0.5f));
    }

    [Test]
    public void HeadKnock_StaysWithinLimitAndIsZeroForPet()
    {
        AvatarInteractionSpec spec = AvatarInteractions.Get(AvatarInteractionKind.Throw);
        float limit = AvatarInteractions.KnockPitchDegrees * AvatarInteractions.KnockMaxScale;
        for (float t = 0f; t < spec.TotalSeconds; t += 0.01f)
            Assert.That(AvatarInteractions.HeadKnock(spec, 0, t).x, Is.GreaterThanOrEqualTo(-limit - 1e-4f));

        Assert.That(AvatarInteractions.ClampKnock(new Vector3(-100f, 100f, -100f)).x, Is.EqualTo(-limit).Within(1e-4f));
        AvatarInteractionSpec pet = AvatarInteractions.Get(AvatarInteractionKind.Pet);
        Assert.That(AvatarInteractions.HeadKnock(pet, 0, 1f), Is.EqualTo(Vector3.zero));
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

            int perThrow = AvatarInteractions.Get(AvatarInteractionKind.Throw).PropCount;
            Assert.That(player.IsPlaying, Is.True);
            Assert.That(player.PlayCount, Is.EqualTo(1));
            Assert.That(player.SpawnedPropCount, Is.EqualTo(perThrow));
            Assert.That(animator.ExpressionLayers.BlendOf(FacialMocapExpressionLayers.ReactionLayer), Is.Zero); // 맞기 전에는 반응 없음

            // 반응 중에 다시 던져도 놀란 표정 세기가 0으로 끊기지 않는다
            animator.ExpressionLayers.SetBlend(FacialMocapExpressionLayers.ReactionLayer, 1f);
            player.Play(AvatarInteractionKind.Throw);
            Assert.That(animator.ExpressionLayers.BlendOf(FacialMocapExpressionLayers.ReactionLayer), Is.EqualTo(1f));

            for (int i = 0; i < AvatarInteractionPlayer.MaxRuns; i++) player.Play(AvatarInteractionKind.Throw);
            Assert.That(player.SpawnedPropCount, Is.EqualTo(perThrow * AvatarInteractionPlayer.MaxRuns)); // 오래된 것부터 지워 상한 유지

            player.Stop();
            Assert.That(player.IsPlaying, Is.False);
            Assert.That(animator.ExpressionLayers.BlendOf(FacialMocapExpressionLayers.ReactionLayer), Is.Zero);
            Assert.That(CountSceneObjects(AvatarInteractionPlayer.ThrowPropName), Is.Zero); // 숨긴 소품까지 씬에 남지 않는다
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static int CountSceneObjects(string name)
    {
        int count = 0;
        foreach (Transform each in Object.FindObjectsOfType<Transform>(true))
            if (each.name == name) count++;
        return count;
    }
}
