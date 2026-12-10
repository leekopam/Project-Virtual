using System.Globalization;
using System.IO;
using System.Text;
using Fusion;
using Fusion.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 실제 Photon 접속 검증용 빌드를 만든다. 머리 뼈 하나만 있는 대체 아바타와 합성 녹화를 쓰므로 모델 없이도 동작한다.
// 배치 실행: Unity.exe -batchmode -projectPath . -executeMethod FacialMocapNetworkSmokeBuilder.Build -smoke-output <폴더> -quit
// 만든 임시 씬·프리팹은 빌드 뒤 지운다.
public static class FacialMocapNetworkSmokeBuilder
{
    private const string TempFolder = "Assets/NetworkSmokeTemp";
    private const string ScenePath = TempFolder + "/NetworkSmoke.unity";
    private const string PrefabPath = TempFolder + "/SmokeAvatar.prefab";
    private const string OutputArgument = "-smoke-output";
    private const string RecordingFileName = "smoke.txt";
    private const float RecordingSeconds = 20f;
    private const float PacketIntervalSeconds = 1f / 30f;
    private const float HeadYawAmplitudeDegrees = 20f;
    private const float HeadYawCycleSeconds = 4f;

    public static void Build()
    {
        string outputFolder = ReadOutputFolder();
        bool succeeded;
        try
        {
            AssetDatabase.CreateFolder("Assets", "NetworkSmokeTemp");
            NetworkObject prefab = CreateAvatarPrefab();
            NetworkProjectConfigUtilities.RebuildPrefabTable();
            CreateScene(prefab);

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

    private static string ReadOutputFolder()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(arguments, OutputArgument);
        bool hasValue = index >= 0 && index + 1 < arguments.Length;
        return hasValue ? arguments[index + 1] : Path.Combine(Path.GetTempPath(), "NetworkSmoke");
    }

    private static NetworkObject CreateAvatarPrefab()
    {
        var root = new GameObject("SmokeAvatar");
        var head = new GameObject("Head").transform;
        head.SetParent(root.transform, false);

        root.AddComponent<NetworkObject>();
        var animator = root.AddComponent<iFacialMocapAnimator>();
        animator.headBone = head;
        animator.enableIdleMotion = false;
        var networkAvatar = root.AddComponent<FacialMocapNetworkAvatar>();
        networkAvatar.animator = animator;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return saved.GetComponent<NetworkObject>();
    }

    private static void CreateScene(NetworkObject avatarPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var replayerObject = new GameObject("Replayer");
        var replayer = replayerObject.AddComponent<FacialMocapPacketReplayer>();
        replayer.recordingFileName = RecordingFileName;

        var sessionObject = new GameObject("NetworkSession");
        var session = sessionObject.AddComponent<FacialMocapNetworkSession>();
        session.avatarPrefab = avatarPrefab;
        session.hostPacketSource = replayer;
        var report = sessionObject.AddComponent<FacialMocapNetworkSmokeReport>();
        report.session = session;
        report.replayer = replayer;

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    // 머리가 좌우로 ±20도 흔들리는 합성 패킷(30Hz). 받은 쪽 로그에서 같은 범위가 보이면 동기화가 된 것이다.
    private static void WriteSyntheticRecording(string folder)
    {
        Directory.CreateDirectory(folder);
        var lines = new StringBuilder();
        for (float time = 0f; time < RecordingSeconds; time += PacketIntervalSeconds)
        {
            float yaw = HeadYawAmplitudeDegrees * Mathf.Sin(2f * Mathf.PI * time / HeadYawCycleSeconds);
            string packet = string.Format(CultureInfo.InvariantCulture, "jawOpen-30|=head#0,{0:F2},0,0,0,0|", yaw);
            FacialMocapRecordingFormat.TryFormatLine((long)(time * 1000f), packet, out string line);
            lines.AppendLine(line);
        }

        File.WriteAllText(Path.Combine(folder, RecordingFileName), lines.ToString());
    }
}
