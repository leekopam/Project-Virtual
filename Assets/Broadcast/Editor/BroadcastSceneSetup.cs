using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// main 씬에 방송용 카메라 3대, 상호작용 재생기, BroadcastController를 붙인다. 이미 있으면 건너뛴다(여러 번 실행해도 같다).
// 배치: Unity.exe -batchmode -projectPath . -executeMethod BroadcastSceneSetup.Setup -quit
public static class BroadcastSceneSetup
{
    private const string MainScenePath = "Assets/Scenes/main.unity";

    [MenuItem("Tools/Project-Virtual/방송 씬 구성")]
    public static void SetupForEditor()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Setup();
    }

    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var animator = Object.FindObjectOfType<iFacialMocapAnimator>();
        if (animator == null || animator.headBone == null)
        {
            Debug.LogError("[BroadcastSetup] main 씬에 머리 뼈가 연결된 iFacialMocapAnimator가 없어 구성하지 않습니다.");
            return;
        }

        if (Camera.main == null)
        {
            Debug.LogError("[BroadcastSetup] main 씬에 MainCamera 태그 카메라가 없어 구성하지 않습니다.");
            return;
        }

        var rig = Object.FindObjectOfType<FacialMocapCameraRig>();
        if (rig == null)
        {
            Transform avatar = animator.transform;
            float faceHeight = animator.headBone.position.y - avatar.position.y + FacialMocapCameraRigFactory.ModelFaceAboveHeadBone;
            rig = FacialMocapCameraRigFactory.Create(Camera.main, avatar.position, avatar.rotation, faceHeight);
        }

        var player = animator.GetComponent<AvatarInteractionPlayer>();
        if (player == null)
        {
            player = animator.gameObject.AddComponent<AvatarInteractionPlayer>();
            player.animator = animator;
        }

        var controller = Object.FindObjectOfType<BroadcastController>();
        if (controller == null)
        {
            controller = new GameObject("Broadcast").AddComponent<BroadcastController>();
            controller.animator = animator;
            controller.cameraRig = rig;
            controller.interactionPlayer = player;
            controller.keyLight = Object.FindObjectOfType<Light>();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[BroadcastSetup] main 씬 방송 구성 완료");
    }
}
