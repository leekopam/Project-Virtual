using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// main 씬에 웹캠 얼굴 추적 공급원(꺼진 상태)과 입력 선택기를 붙인다. 이미 있으면 건너뛴다.
// 배치: Unity.exe -batchmode -projectPath . -executeMethod WebcamSceneSetup.Setup -quit
public static class WebcamSceneSetup
{
    private const string MainScenePath = "Assets/Scenes/main.unity";
    private const string ModelPath = "Packages/com.github.homuler.mediapipe/PackageResources/MediaPipe/face_landmarker_v2_with_blendshapes.bytes";

    [MenuItem("Tools/Project-Virtual/웹캠 얼굴 추적 구성")]
    public static void SetupForEditor()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Setup();
    }

    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var animator = Object.FindObjectOfType<iFacialMocapAnimator>();
        if (animator == null || animator.packetSource == null)
        {
            Debug.LogError("[WebcamSetup] main 씬에 iPhone 공급원이 연결된 iFacialMocapAnimator가 없어 구성하지 않습니다.");
            return;
        }

        if (Object.FindObjectOfType<FacialMocapInputSelector>(true) != null)
        {
            Debug.Log("[WebcamSetup] 이미 구성돼 있습니다.");
            return;
        }

        var selector = new GameObject("FaceInputSelector").AddComponent<FacialMocapInputSelector>();
        selector.animator = animator;
        selector.iphoneSource = animator.packetSource;
        selector.webcamSource = CreateWebcamSource();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[WebcamSetup] main 씬 웹캠 구성 완료(웹캠 공급원 {(selector.webcamSource != null ? "있음" : "없음")})");
    }

    // 꺼진 객체로 만들어 쓰지 않을 때 카메라를 점유하지 않게 한다. MediaPipe 패키지가 없으면 null.
    public static MonoBehaviour CreateWebcamSource()
    {
#if PROJECT_VIRTUAL_MEDIAPIPE
        var model = AssetDatabase.LoadAssetAtPath<TextAsset>(ModelPath);
        if (model == null)
        {
            Debug.LogError($"[WebcamSetup] 얼굴 모델을 찾지 못해 웹캠 공급원을 만들지 않습니다: {ModelPath}");
            return null;
        }

        var webcamObject = new GameObject("WebcamFace");
        webcamObject.SetActive(false);
        var source = webcamObject.AddComponent<WebcamFaceSource>();
        source.model = model;
        return source;
#else
        Debug.LogWarning("[WebcamSetup] MediaPipe 패키지가 없어 웹캠 공급원을 만들지 않습니다.");
        return null;
#endif
    }
}
