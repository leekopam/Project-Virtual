// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using Fusion;
using UnityEngine;

// 현재 카메라 번호를 호스트가 소유하고 모든 화면에 맞춘다. 누구든 1·2·3 키로 호스트에 변경을 요청한다.
// 요청이 겹치면 호스트에 마지막으로 도착한 요청이 남는다. 번호는 네트워크 상태라 늦게 들어온 클라이언트도 같은 카메라로 시작한다.
// ponytail: 퍼포머가 한 명이라 아바타 프리팹에 함께 붙인다. 퍼포머가 여럿이 되면 별도 네트워크 객체로 옮긴다.
public sealed class FacialMocapCameraDirector : NetworkBehaviour
{
    private static readonly KeyCode[] CameraKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };

    private FacialMocapCameraRig rig;

    public static int CameraKeyCount => CameraKeys.Length;

    [Networked] public int CameraIndex { get; private set; }

    public int AppliedIndex => rig != null ? rig.CurrentIndex : -1;

    public override void Spawned()
    {
        rig = FindObjectOfType<FacialMocapCameraRig>();
        if (rig == null) Debug.LogWarning("[CameraDirector] 씬에 FacialMocapCameraRig가 없어 카메라 전환을 화면에 반영하지 않습니다.");
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid) return;

        for (int index = 0; index < CameraKeys.Length; index++)
        {
            if (Input.GetKeyDown(CameraKeys[index]))
                RequestCamera(index);
        }
    }

    public void RequestCamera(int index)
    {
        RPC_RequestCamera(index);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestCamera(int index)
    {
        bool isKnownCamera = rig != null && rig.IsValidIndex(index);
        if (!isKnownCamera) return;

        CameraIndex = index;
    }

    public override void Render()
    {
        bool needsCameraChange = rig != null && rig.CurrentIndex != CameraIndex;
        if (needsCameraChange)
            rig.Select(CameraIndex);
    }
}
#endif
