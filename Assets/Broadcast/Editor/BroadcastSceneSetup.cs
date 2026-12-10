using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// main 씬에 방송용 카메라 3대, 상호작용 재생기, 마이크 립싱크, Spout 출력, BroadcastController를 붙인다. 이미 있으면 건너뛴다(여러 번 실행해도 같다).
// 배치: Unity.exe -batchmode -projectPath . -executeMethod BroadcastSceneSetup.Setup -quit
public static class BroadcastSceneSetup
{
    private const string MainScenePath = "Assets/Scenes/main.unity";
    private const string SpoutResourcesPath = "Packages/jp.keijiro.klak.spout/Editor/SpoutResources.asset";
    private const string SpoutSenderName = "Project-Virtual";
    private const string LipSyncProfilePath = "Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample.asset";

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

        // 사용자가 꺼 둔 객체도 찾아야 다시 실행했을 때 중복으로 만들지 않는다.
        if (Object.FindObjectOfType<BroadcastLipSync>(true) == null) CreateLipSync(animator);
        if (Object.FindObjectOfType<Klak.Spout.SpoutSender>(true) == null) CreateSpoutSender();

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

    // 게임 화면을 알파 포함으로 Spout에 보낸다. 기본 렌더 파이프라인이라 카메라 캡처 방식(SRP 전용)은 쓸 수 없다.
    // 아바타만 합성하려면 BroadcastController 배경을 Transparent로 두고 OBS Spout2 플러그인에서 받는다.
    private static void CreateSpoutSender()
    {
        var resources = AssetDatabase.LoadAssetAtPath<Klak.Spout.SpoutResources>(SpoutResourcesPath);
        if (resources == null)
        {
            Debug.LogError($"[BroadcastSetup] Spout 리소스를 찾지 못해 Spout 출력을 만들지 않습니다: {SpoutResourcesPath}");
            return;
        }

        var sender = new GameObject("SpoutOutput").AddComponent<Klak.Spout.SpoutSender>();
        sender.SetResources(resources);
        sender.spoutName = SpoutSenderName;
        sender.captureMethod = Klak.Spout.CaptureMethod.GameView;
        sender.keepAlpha = true;
    }

    // 마이크(기본 장치) → uLipSync(기본 음소 프로필) → 립싱크 표정 층
    private static void CreateLipSync(iFacialMocapAnimator animator)
    {
        var profile = AssetDatabase.LoadAssetAtPath<uLipSync.Profile>(LipSyncProfilePath);
        if (profile == null)
        {
            Debug.LogError($"[BroadcastSetup] 립싱크 프로필을 찾지 못해 립싱크를 만들지 않습니다: {LipSyncProfilePath}");
            return;
        }

        var lipSyncObject = new GameObject("LipSync");
        lipSyncObject.AddComponent<AudioSource>();
        lipSyncObject.AddComponent<uLipSync.uLipSyncMicrophone>();
        var engine = lipSyncObject.AddComponent<uLipSync.uLipSync>();
        engine.profile = profile;
        engine.outputSoundGain = 0f; // 마이크 소리를 스피커로 되돌려 내보내지 않는다
        var bridge = lipSyncObject.AddComponent<BroadcastLipSync>();
        bridge.animator = animator;
        bridge.lipSync = engine;
    }
}
