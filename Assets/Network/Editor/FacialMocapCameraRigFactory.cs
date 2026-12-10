using Unity.Cinemachine;
using UnityEngine;

// 정면 클로즈업·상반신·전신 카메라 3대와 CinemachineBrain을 만든다. 네트워크 확인 씬과 방송 씬이 같은 구도를 쓴다.
public static class FacialMocapCameraRigFactory
{
    private const float ReferenceFaceHeight = 1.5f; // 아래 구도표의 기준 얼굴 높이
    private const float CameraBlendSeconds = 0.8f;
    public const float ModelFaceAboveHeadBone = 0.07f; // VRM 머리 뼈는 목 쪽에 있어 얼굴 중심은 조금 위다

    // 아바타가 +Z를 볼 때의 (카메라 위치, 바라보는 지점)
    private static readonly (Vector3 position, Vector3 lookAt)[] CameraShots =
    {
        (new Vector3(0f, 1.5f, 0.8f), new Vector3(0f, 1.48f, 0f)),
        (new Vector3(0f, 1.35f, 1.8f), new Vector3(0f, 1.3f, 0f)),
        (new Vector3(0f, 1.0f, 3.8f), new Vector3(0f, 0.9f, 0f)),
    };

    // 구도표를 아바타 위치·방향에 맞춰 돌리고, 실제 얼굴 높이(아바타 발 기준)만큼 위아래로 옮긴다.
    public static FacialMocapCameraRig Create(Camera mainCamera, Vector3 avatarPosition, Quaternion avatarRotation, float faceHeight)
    {
        var brain = mainCamera.GetComponent<CinemachineBrain>();
        if (brain == null) brain = mainCamera.gameObject.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, CameraBlendSeconds);

        var heightShift = new Vector3(0f, faceHeight - ReferenceFaceHeight, 0f);
        var rig = new GameObject("CameraRig").AddComponent<FacialMocapCameraRig>();
        rig.cameras = new CinemachineCamera[CameraShots.Length];
        for (int i = 0; i < CameraShots.Length; i++)
        {
            Vector3 position = avatarPosition + avatarRotation * (CameraShots[i].position + heightShift);
            Vector3 lookAt = avatarPosition + avatarRotation * (CameraShots[i].lookAt + heightShift);
            var shot = new GameObject($"Camera{i + 1}").AddComponent<CinemachineCamera>();
            shot.transform.SetParent(rig.transform, false);
            shot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
            shot.Priority = i == 0 ? FacialMocapCameraRig.ActivePriority : FacialMocapCameraRig.InactivePriority;
            rig.cameras[i] = shot;
        }

        return rig;
    }
}
