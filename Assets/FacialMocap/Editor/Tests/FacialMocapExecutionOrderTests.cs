using System;
using NUnit.Framework;
using UnityEngine;
using UniVRM10;

// VRM 런타임이 표정·눈 뼈를 덮어쓰지 않도록 적용 순서가 VRM 뒤에 있는지 확인한다.
public class FacialMocapExecutionOrderTests
{
    [Test]
    public void AnimatorRunsAfterVrmRuntime()
    {
        Assert.Greater(OrderOf(typeof(iFacialMocapAnimator)), OrderOf(typeof(Vrm10Instance)));
    }

    [TestCase(typeof(VmcOscSender))]
    [TestCase(typeof(FacialMocapHeadStepMeter))]
    public void ReadersRunAfterAnimator(Type reader)
    {
        Assert.Greater(OrderOf(reader), OrderOf(typeof(iFacialMocapAnimator)));
    }

    [Test]
    public void HeadStepMeterIgnoresInteractionKnock()
    {
        Assert.Less(OrderOf(typeof(FacialMocapHeadStepMeter)), OrderOf(typeof(AvatarInteractionPlayer)));
    }

    private static int OrderOf(Type type)
    {
        var attribute = (DefaultExecutionOrder)Attribute.GetCustomAttribute(type, typeof(DefaultExecutionOrder));
        return attribute != null ? attribute.order : 0;
    }
}
