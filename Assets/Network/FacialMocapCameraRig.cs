using Unity.Cinemachine;
using UnityEngine;

// 씬의 Cinemachine 카메라 묶음. 고른 카메라의 우선순위를 올리면 CinemachineBrain이 부드럽게 전환한다.
// 어떤 카메라를 쓸지는 네트워크(FacialMocapCameraDirector)가 정하고, 이 컴포넌트는 화면에 반영만 한다.
public sealed class FacialMocapCameraRig : MonoBehaviour
{
    public const int ActivePriority = 10;
    public const int InactivePriority = 0;

    [Tooltip("순서대로 1·2·3번 카메라(정면 클로즈업, 상반신, 전신)")]
    public CinemachineCamera[] cameras = new CinemachineCamera[0];

    public int CurrentIndex { get; private set; } = -1;

    public bool IsValidIndex(int index) => index >= 0 && index < cameras.Length;

    public void Select(int index)
    {
        if (!IsValidIndex(index))
        {
            Debug.LogWarning($"[CameraRig] 없는 카메라 번호입니다: {index}");
            return;
        }

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
                cameras[i].Priority = i == index ? ActivePriority : InactivePriority;
        }

        CurrentIndex = index;
    }
}
