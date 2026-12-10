// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using System.Collections.Generic;
using Fusion;
using UnityEngine;

// 호스트(퍼포머)의 보정·필터 완료 표정을 70바이트 프레임으로 동기화하고, 시청 클라이언트 아바타에 적용한다.
// 같은 아바타 프리팹에 iFacialMocapAnimator와 함께 붙인다. 호스트는 애니메이터가 iFacialMocap을 받아 적용하고,
// 클라이언트는 애니메이터를 끄고 받은 프레임을 같은 One Euro 필터로 적용한다.
// ponytail: 받은 쪽 끊김 흡수는 Fusion 보간 대신 기존 One Euro 필터를 재사용한다. 손실 내성 기준을 못 넘으면 보간 버퍼로 교체한다.
// VRM 1.0 런타임(Vrm10Instance)이 LateUpdate에서 표정·눈 뼈를 덮어쓰므로 받은 값 적용은 애니메이터와 같은 순서 값, 즉 VRM(11000) 뒤에 한다.
[DefaultExecutionOrder(iFacialMocapAnimator.ExecutionOrder)]
public sealed class FacialMocapNetworkAvatar : NetworkBehaviour
{
    [Tooltip("같은 아바타의 iFacialMocapAnimator. 호스트에서는 값 출처, 클라이언트에서는 뼈·메시·필터 설정 출처로 쓴다.")]
    public iFacialMocapAnimator animator;

    private readonly float[] weights = new float[FacialMocapFrameCodec.WeightCount];
    private readonly byte[] frameBuffer = new byte[FacialMocapFrameCodec.FrameSize];
    private readonly Dictionary<string, float> remoteTargets = new Dictionary<string, float>();
    private FacialMocapRigApplier remoteApplier;
    private IReadOnlyList<string> remoteAvatarNames;
    private FacialMocapRigAngles remoteAngles;
    private bool hasRemoteFrame;

    // 시청 클라이언트가 마지막으로 받은 머리 각도(접속 검증 로그용)
    public Vector3 LastReceivedHead { get; private set; }

    [Networked, Capacity(FacialMocapFrameCodec.FrameSize)]
    private NetworkArray<byte> Frame => default;

    public override void Spawned()
    {
        if (animator == null)
        {
            Debug.LogError("[NetworkAvatar] iFacialMocapAnimator가 연결되지 않았습니다.");
            return;
        }

        if (HasStateAuthority) return;

        // 시청 클라이언트는 직접 수신하지 않고 호스트 값만 적용한다.
        animator.enabled = false;
        remoteApplier = new FacialMocapRigApplier(
            animator.faceMeshRenderer != null ? animator.faceMeshRenderer : FacialMocapBoneResolver.FindFaceMesh(animator),
            animator.headBone != null ? animator.headBone : FacialMocapBoneResolver.FindHeadBone(animator),
            animator.leftEyeBone != null ? animator.leftEyeBone : FacialMocapBoneResolver.FindEyeBone(animator, true),
            animator.rightEyeBone != null ? animator.rightEyeBone : FacialMocapBoneResolver.FindEyeBone(animator, false));
        remoteAvatarNames = FacialMocapExpressionRemapper.AvatarNamesInArKitOrder(animator.expressionNaming);
    }

    public override void FixedUpdateNetwork()
    {
        bool isHostWithSource = HasStateAuthority && animator != null;
        if (!isHostWithSource) return;
        if (!animator.TryCopyNetworkFrame(weights, out FacialMocapRigAngles angles)) return;

        FacialMocapFrameCodec.Encode(weights, angles, frameBuffer);
        for (int index = 0; index < frameBuffer.Length; index++)
            Frame.Set(index, frameBuffer[index]);
    }

    public override void Render()
    {
        if (remoteApplier == null) return;

        for (int index = 0; index < frameBuffer.Length; index++)
            frameBuffer[index] = Frame[index];
        if (!FacialMocapFrameCodec.TryDecode(frameBuffer, weights, out FacialMocapRigAngles angles)) return;

        LastReceivedHead = angles.Head;
        remoteTargets.Clear();
        for (int index = 0; index < weights.Length; index++)
            remoteTargets[remoteAvatarNames[index]] = weights[index];
        remoteAngles = angles;
        hasRemoteFrame = true;
    }

    // Render는 VRM 런타임보다 먼저 불릴 수 있어 해독만 하고, 실제 적용은 VRM 뒤 LateUpdate에서 한다.
    private void LateUpdate()
    {
        if (remoteApplier == null || !hasRemoteFrame) return;
        remoteApplier.Apply(remoteTargets, remoteAngles, Time.deltaTime, animator.smoothing);
    }
}
#endif
