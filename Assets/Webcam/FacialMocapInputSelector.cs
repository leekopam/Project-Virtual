using System;
using UnityEngine;

// main 씬 표정 입력 선택. 애니메이터가 Start에서 공급원을 구독하기 전에(Awake) 한 공급원만 켜고 연결한다.
// 실행 인자 -mocap-source webcam|live가 인스펙터 값보다 우선한다.
public sealed class FacialMocapInputSelector : MonoBehaviour
{
    public iFacialMocapAnimator animator;
    public MonoBehaviour iphoneSource;
    public MonoBehaviour webcamSource;
    [Tooltip("실행 인자가 없을 때 웹캠을 쓸지")]
    public bool useWebcam;

    private void Awake()
    {
        FacialMocapInputKind requested = FacialMocapInputArguments.Requested(Environment.GetCommandLineArgs());
        bool wantsWebcam = requested == FacialMocapInputKind.Webcam || (requested == FacialMocapInputKind.Default && useWebcam);
        if (wantsWebcam && webcamSource == null)
        {
            Debug.LogError("[FaceInput] 웹캠 얼굴 추적이 없어 iPhone 입력을 씁니다. MediaPipe 패키지가 설치됐는지 확인하세요.");
            wantsWebcam = false;
        }

        if (wantsWebcam && !TryActivate(webcamSource))
        {
            // 웹캠 장치 없음·모델 오류 등으로 공급원이 스스로 꺼지면 iPhone 입력으로 돌아간다.
            Debug.LogError("[FaceInput] 웹캠 얼굴 추적을 시작하지 못해 iPhone 입력을 씁니다.");
            wantsWebcam = false;
        }

        MonoBehaviour chosen = wantsWebcam ? webcamSource : iphoneSource;
        MonoBehaviour unused = wantsWebcam ? iphoneSource : webcamSource;
        // 웹캠과 iPhone 수신기가 같은 객체를 쓰지 않으므로 객체 단위로 끈다(UDP 포트·카메라 점유 해제).
        if (unused != null) unused.gameObject.SetActive(false);
        if (chosen == null) return;

        chosen.gameObject.SetActive(true);
        if (animator != null) animator.packetSource = chosen;
        Debug.Log($"[FaceInput] 표정 입력: {(wantsWebcam ? "웹캠 얼굴 추적" : "iPhone")}");
    }

    // 켜는 순간(OnEnable) 실패하면 공급원이 enabled를 끈다.
    private static bool TryActivate(MonoBehaviour source)
    {
        source.gameObject.SetActive(true);
        return source.isActiveAndEnabled;
    }
}
