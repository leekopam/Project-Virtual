// Fusion SDK가 있을 때만 컴파일한다(FusionSdkDefine 참고).
#if PROJECT_VIRTUAL_FUSION
using System.Globalization;
using System.IO;
using System.Text;
using Fusion;
using Fusion.Editor;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 네트워크 확인용 씬·빌드를 만든다. 모델 파일(Git 제외)이 있으면 main 씬 아바타를 그대로 복사해 쓰고,
// 없으면 머리 상자와 jawOpen 표정 하나만 있는 대체 아바타를 쓴다. 카메라 3대, 화면 통계, 합성 녹화를 쓴다. 표정 이름은 ARKit 체계를 그대로 써서 실제 매핑 경로를 거친다.
// 배치 빌드: Unity.exe -batchmode -projectPath . -executeMethod FacialMocapNetworkSmokeBuilder.Build -smoke-output <폴더>
// 에디터: Tools > Project-Virtual > 네트워크 확인 씬 만들기 (Assets/NetworkSmokeTemp, Git 제외)
public static class FacialMocapNetworkSmokeBuilder
{
    private const string TempFolder = "Assets/NetworkSmokeTemp";
    private const string MainScenePath = "Assets/Scenes/main.unity";
    private const string ScenePath = TempFolder + "/NetworkSmoke.unity";
    private const string PrefabPath = TempFolder + "/SmokeAvatar.prefab";
    private const string MouthMeshPath = TempFolder + "/SmokeMouth.asset";
    private const string OutputArgument = "-smoke-output";
    private const string RecordingFileName = "smoke.txt";
    private const string JawOpenName = "jawOpen";
    private const float RecordingSeconds = 20f;
    private const float PacketIntervalSeconds = 1f / 30f;
    private const float HeadYawAmplitudeDegrees = 20f;
    private const float HeadYawCycleSeconds = 4f;
    private const float JawCycleSeconds = 2f;
    private const float HeadHeight = 1.5f;
    private const float ModelFaceAboveHeadBone = 0.07f; // VRM 머리 뼈는 목 쪽에 있어 얼굴 중심은 조금 위다
    private const float CameraBlendSeconds = 0.8f;
    private const float JawCenterWeight = 50f;
    private const float JawSwingWeight = 50f;
    private const float MouthOpenStretch = 3f;
    private static readonly Vector3 BodyPosition = new Vector3(0f, 0.85f, 0f);
    private static readonly Vector3 BodyScale = new Vector3(0.4f, 0.6f, 0.25f);
    private static readonly Vector3 HeadScale = new Vector3(0.22f, 0.26f, 0.22f);
    private static readonly Vector3 MouthPosition = new Vector3(0f, -0.07f, 0.115f);
    private static readonly Vector3 MouthScale = new Vector3(0.1f, 0.025f, 0.02f);

    // 정면 클로즈업, 상반신, 전신: (카메라 위치, 바라보는 지점)
    private static readonly (Vector3 position, Vector3 lookAt)[] CameraShots =
    {
        (new Vector3(0f, 1.5f, 0.8f), new Vector3(0f, 1.48f, 0f)),
        (new Vector3(0f, 1.35f, 1.8f), new Vector3(0f, 1.3f, 0f)),
        (new Vector3(0f, 1.0f, 3.8f), new Vector3(0f, 0.9f, 0f)),
    };

    public static void Build()
    {
        string outputFolder = ReadOutputFolder();
        bool succeeded;
        try
        {
            CreateSceneAssets();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outputFolder, "NetworkSmoke.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[SmokeBuilder] 빌드 결과: {report.summary.result}, {report.summary.totalErrors}개 오류");

            WriteSyntheticRecording(Path.Combine(outputFolder, "Recordings"));
            succeeded = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }
        finally
        {
            AssetDatabase.DeleteAsset(TempFolder);
            NetworkProjectConfigUtilities.RebuildPrefabTable();
        }

        // 정리가 끝난 뒤에 종료해야 임시 씬·프리팹이 남지 않는다.
        EditorApplication.Exit(succeeded ? 0 : 1);
    }

    [MenuItem("Tools/Project-Virtual/네트워크 확인 씬 만들기")]
    public static void CreateForEditor()
    {
        // main 씬을 열어 아바타를 복사하므로 저장하지 않은 씬 변경이 사라지지 않게 먼저 묻는다.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        CreateSceneAssets();
        WriteSyntheticRecording(FacialMocapRecordingFiles.Folder);
        EditorSceneManager.OpenScene(ScenePath);
        Debug.Log($"[SmokeBuilder] {ScenePath}를 열었습니다. Play 하면 호스트로 시작합니다.");
    }

    private static void CreateSceneAssets()
    {
        AssetDatabase.CreateFolder("Assets", "NetworkSmokeTemp");
        NetworkObject prefab = CreateAvatarPrefab(out float faceHeight);
        NetworkProjectConfigUtilities.RebuildPrefabTable();
        CreateScene(prefab, faceHeight);
    }

    private static string ReadOutputFolder()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(arguments, OutputArgument);
        bool hasValue = index >= 0 && index + 1 < arguments.Length;
        return hasValue ? arguments[index + 1] : Path.Combine(Path.GetTempPath(), "NetworkSmoke");
    }

    private static NetworkObject CreateAvatarPrefab(out float faceHeight)
    {
        GameObject root = TryCopyMainSceneAvatar(out faceHeight);
        if (root == null)
        {
            root = CreateBoxAvatar();
            faceHeight = HeadHeight;
        }

        var animator = root.GetComponent<iFacialMocapAnimator>();
        root.AddComponent<NetworkObject>();
        var networkAvatar = root.AddComponent<FacialMocapNetworkAvatar>();
        networkAvatar.animator = animator;
        root.AddComponent<FacialMocapCameraDirector>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return saved.GetComponent<NetworkObject>();
    }

    // main 씬 아바타(VRM 모델, 씬에서 바꾼 메시 표시 상태 포함)를 복사한다. 모델 파일이 없으면 null.
    private static GameObject TryCopyMainSceneAvatar(out float faceHeight)
    {
        faceHeight = 0f;
        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var source = Object.FindObjectOfType<iFacialMocapAnimator>();
        bool hasModel = source != null && source.headBone != null && source.faceMeshRenderer != null;
        if (!hasModel)
        {
            Debug.Log("[SmokeBuilder] main 씬에 모델이 없어 대체 아바타를 씁니다.");
            return null;
        }

        GameObject copy = Object.Instantiate(source.gameObject);
        copy.name = "ModelAvatar";
        // 카메라가 +Z 쪽에서 원점을 보므로 모델 정면(+Z)을 그대로 둔다.
        copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var animator = copy.GetComponent<iFacialMocapAnimator>();
        animator.packetSource = null; // 세션이 생성 시 호스트 입력을 연결한다
        faceHeight = animator.headBone.position.y + ModelFaceAboveHeadBone;
        Debug.Log($"[SmokeBuilder] main 씬 모델을 아바타로 씁니다(얼굴 높이 {faceHeight:F2}m).");
        return copy;
    }

    private static GameObject CreateBoxAvatar()
    {
        var root = new GameObject("SmokeAvatar");
        AddVisual(PrimitiveType.Capsule, root.transform, BodyPosition, BodyScale);
        var head = new GameObject("Head").transform;
        head.SetParent(root.transform, false);
        head.localPosition = new Vector3(0f, HeadHeight, 0f);
        AddVisual(PrimitiveType.Cube, head, Vector3.zero, HeadScale);

        var animator = root.AddComponent<iFacialMocapAnimator>();
        animator.headBone = head;
        animator.faceMeshRenderer = CreateMouth(head);
        animator.enableIdleMotion = false;
        return root;
    }

    private static void AddVisual(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 localScale)
    {
        GameObject visual = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = localPosition;
        visual.transform.localScale = localScale;
    }

    // 입 상자: jawOpen 값만큼 아래로 늘어나 화면(지연 측정 카메라)에서 입 벌림이 보이게 한다.
    private static SkinnedMeshRenderer CreateMouth(Transform head)
    {
        Mesh mesh = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        mesh.name = "SmokeMouth";
        Vector3[] vertices = mesh.vertices;
        var deltas = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            deltas[i] = vertices[i].y < 0f ? Vector3.down * MouthOpenStretch : Vector3.zero;
        mesh.AddBlendShapeFrame(JawOpenName, FacialMocapBlendShapeParser.MaxWeight, deltas, null, null);
        AssetDatabase.CreateAsset(mesh, MouthMeshPath);

        var mouth = new GameObject("Mouth");
        mouth.transform.SetParent(head, false);
        mouth.transform.localPosition = MouthPosition;
        mouth.transform.localScale = MouthScale;
        var renderer = mouth.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = mesh;
        renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        return renderer;
    }

    private static void CreateScene(NetworkObject avatarPrefab, float faceHeight)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var replayer = new GameObject("Replayer").AddComponent<FacialMocapPacketReplayer>();
        replayer.recordingFileName = RecordingFileName;
        var liveReceiver = new GameObject("LiveReceiver").AddComponent<UDPReceiver>();
        liveReceiver.gameObject.SetActive(false);

        var sessionObject = new GameObject("NetworkSession");
        var session = sessionObject.AddComponent<FacialMocapNetworkSession>();
        session.avatarPrefab = avatarPrefab;
        session.hostPacketSource = replayer;
        session.livePacketSource = liveReceiver;
        var overlay = sessionObject.AddComponent<FacialMocapNetworkStatsOverlay>();
        overlay.session = session;
        overlay.replayer = replayer;
        var report = sessionObject.AddComponent<FacialMocapNetworkSmokeReport>();
        report.overlay = overlay;
        report.replayer = replayer;
        sessionObject.AddComponent<DemoCaptureRecorder>(); // -capture-out을 줄 때만 화면을 저장한다(시연 영상용).

        CreateCameraRig(faceHeight);
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    // 카메라 구도는 대체 아바타 얼굴 높이 기준이라 실제 얼굴 높이만큼 위아래로 옮긴다.
    private static void CreateCameraRig(float faceHeight)
    {
        var heightShift = new Vector3(0f, faceHeight - HeadHeight, 0f);
        Camera mainCamera = Camera.main;
        var brain = mainCamera.gameObject.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, CameraBlendSeconds);

        var rig = new GameObject("CameraRig").AddComponent<FacialMocapCameraRig>();
        rig.cameras = new CinemachineCamera[CameraShots.Length];
        for (int i = 0; i < CameraShots.Length; i++)
        {
            var shot = new GameObject($"Camera{i + 1}").AddComponent<CinemachineCamera>();
            shot.transform.SetParent(rig.transform, false);
            shot.transform.position = CameraShots[i].position + heightShift;
            shot.transform.rotation = Quaternion.LookRotation(CameraShots[i].lookAt - CameraShots[i].position);
            shot.Priority = i == 0 ? FacialMocapCameraRig.ActivePriority : FacialMocapCameraRig.InactivePriority;
            rig.cameras[i] = shot;
        }
    }

    // 머리 좌우 ±20도(4초 주기), 입 0~100(2초 주기)의 합성 패킷(30Hz). 받은 쪽에서 같은 움직임이 보이면 동기화가 된 것이다.
    private static void WriteSyntheticRecording(string folder)
    {
        Directory.CreateDirectory(folder);
        var lines = new StringBuilder();
        for (float time = 0f; time < RecordingSeconds; time += PacketIntervalSeconds)
        {
            float yaw = HeadYawAmplitudeDegrees * Mathf.Sin(2f * Mathf.PI * time / HeadYawCycleSeconds);
            float jaw = JawCenterWeight + JawSwingWeight * Mathf.Sin(2f * Mathf.PI * time / JawCycleSeconds);
            string packet = string.Format(CultureInfo.InvariantCulture, "jawOpen-{0:F0}|=head#0,{1:F2},0,0,0,0|", jaw, yaw);
            FacialMocapRecordingFormat.TryFormatLine((long)(time * 1000f), packet, out string line);
            lines.AppendLine(line);
        }

        File.WriteAllText(Path.Combine(folder, RecordingFileName), lines.ToString());
    }
}
#endif
