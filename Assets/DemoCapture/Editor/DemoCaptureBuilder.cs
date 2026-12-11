using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// main 씬 사본을 녹화 재생 입력 + 캡처 장치로 바꿔 시연·측정용 실행 파일을 만든다. main.unity는 바꾸지 않는다.
// 배치 빌드: Unity.exe -batchmode -quit -projectPath . -executeMethod DemoCaptureBuilder.Build -capture-build-output <폴더>
// 실행 예: DemoCapture.exe -batchmode -capture-out <폴더> -capture-recording motion_check.txt -capture-loop 0
public static class DemoCaptureBuilder
{
    private const string SourceScene = "Assets/Scenes/main.unity";
    private const string TempFolder = "Assets/DemoCaptureTemp";
    private const string TempScene = TempFolder + "/DemoCapture.unity";
    private const string OutputArgument = "-capture-build-output";
    private const string ExecutableName = "DemoCapture.exe";
    private const string RecordingsFolderName = "Recordings";
    private const string RecordingPattern = "*.txt";

    public static void Build()
    {
        bool succeeded = false;
        try
        {
            string outputFolder = ReadOutputFolder();
            CreateCaptureScene();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { TempScene },
                locationPathName = Path.Combine(outputFolder, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"[DemoCaptureBuilder] 빌드 결과: {report.summary.result}, {report.summary.totalErrors}개 오류");
            if (report.summary.result == BuildResult.Succeeded)
            {
                CopyRecordings(Path.Combine(outputFolder, RecordingsFolderName));
                succeeded = true;
            }
        }
        catch (Exception exception)
        {
            Debug.LogError($"[DemoCaptureBuilder] 빌드 실패: {exception}");
        }
        finally
        {
            AssetDatabase.DeleteAsset(TempFolder);
        }

        // 임시 씬을 지운 뒤에 종료해야 저장소에 남지 않는다.
        EditorApplication.Exit(succeeded ? 0 : 1);
    }

    private static string ReadOutputFolder()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, OutputArgument);
        bool hasValue = index >= 0 && index + 1 < arguments.Length && !arguments[index + 1].StartsWith("-", StringComparison.Ordinal);
        if (!hasValue) throw new ArgumentException($"{OutputArgument} <폴더>를 지정하세요.");
        return arguments[index + 1];
    }

    // 실시간 수신기·마이크 립싱크는 끄고(다른 컴포넌트는 유지) 재생기를 표정 공급원으로 연결한다.
    private static void CreateCaptureScene()
    {
        if (!AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.CreateFolder("Assets", "DemoCaptureTemp");
        var scene = EditorSceneManager.OpenScene(SourceScene);

        var animator = UnityEngine.Object.FindObjectOfType<iFacialMocapAnimator>();
        if (animator == null) throw new InvalidOperationException($"{SourceScene}에 iFacialMocapAnimator가 없습니다.");

        var liveReceiver = UnityEngine.Object.FindObjectOfType<UDPReceiver>();
        if (liveReceiver != null) liveReceiver.enabled = false;

        // 캡처는 녹화 재생만으로 같은 결과가 나와야 하므로 마이크 립싱크를 끈다(입력 끊김 구간에서 주변 소리로 입이 움직이지 않게).
        var lipSync = UnityEngine.Object.FindObjectOfType<BroadcastLipSync>();
        if (lipSync != null) lipSync.gameObject.SetActive(false);
        var spout = UnityEngine.Object.FindObjectOfType<Klak.Spout.SpoutSender>();
        if (spout != null) spout.enabled = false; // 기본은 송출하지 않고, -capture-spout 1일 때만 DemoCaptureRecorder가 켠다

        var inputSelector = UnityEngine.Object.FindObjectOfType<FacialMocapInputSelector>(true);
        if (inputSelector != null) inputSelector.gameObject.SetActive(false); // 재생기 연결을 Awake에서 되돌리지 않게 한다

        var replayer = new GameObject("DemoReplayer").AddComponent<FacialMocapPacketReplayer>();
        animator.packetSource = replayer;
        new GameObject("DemoCaptureRecorder").AddComponent<DemoCaptureRecorder>();
        EditorSceneManager.SaveScene(scene, TempScene, true);
    }

    // 실행 파일 옆 Recordings 폴더에서 녹화를 찾으므로 프로젝트 녹화를 함께 복사한다.
    private static void CopyRecordings(string destination)
    {
        string source = FacialMocapRecordingFiles.Folder;
        if (!Directory.Exists(source))
        {
            Debug.LogWarning($"[DemoCaptureBuilder] 녹화 폴더가 없습니다: {source}");
            return;
        }

        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source, RecordingPattern))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
    }
}
