using System;

// 표정 입력 선택 실행 인자: -mocap-source live(iPhone 실시간) | webcam(웹캠 얼굴 추적). 없으면 씬 기본값.
// 입력은 한 번에 하나만 쓴다(두 공급원을 섞지 않는다).
public enum FacialMocapInputKind
{
    Default,
    Live,
    Webcam,
}

public static class FacialMocapInputArguments
{
    public const string SourceArgument = "-mocap-source";
    private const string LiveValue = "live";
    private const string WebcamValue = "webcam";

    public static FacialMocapInputKind Requested(string[] arguments)
    {
        int index = Array.IndexOf(arguments ?? Array.Empty<string>(), SourceArgument);
        bool hasValue = index >= 0 && index + 1 < arguments.Length;
        if (!hasValue) return FacialMocapInputKind.Default;

        string value = arguments[index + 1];
        if (string.Equals(value, LiveValue, StringComparison.OrdinalIgnoreCase)) return FacialMocapInputKind.Live;
        if (string.Equals(value, WebcamValue, StringComparison.OrdinalIgnoreCase)) return FacialMocapInputKind.Webcam;
        return FacialMocapInputKind.Default;
    }
}
