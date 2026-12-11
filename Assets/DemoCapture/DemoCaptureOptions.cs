using System;
using System.Globalization;

// 시연·측정 캡처 실행 인자. -capture-out이 없으면 캡처를 끈 상태로 두어 일반 실행에는 영향이 없다.
//   -capture-out <폴더>        : 프레임(JPG)·값(values.csv)·요약(summary.txt)을 저장할 폴더
//   -capture-seconds 30        : 캡처 시간(초), 끝나면 종료
//   -capture-fps 30            : 초당 저장 프레임 수
//   -capture-recording <파일>  : 재생할 Recordings 안 파일 이름
//   -capture-loop 0|1          : 녹화 반복 재생 여부(0이면 끝난 뒤 입력 끊김 상태가 된다)
//   -capture-loss 10           : 재생 입력 손실 모의 비율(%)
//   -capture-filter 0|1        : One Euro 필터 사용 여부
//   -capture-spout 0|1         : Spout 송출 여부(기본 끔, OBS 시연 녹화 때만 켠다)
//   -capture-live 0|1          : 녹화 재생 대신 iPhone 실시간 입력을 받고 원본 패킷도 Recordings에 기록(기본 끔)
//   -capture-alpha 0|1         : 프레임을 투명도 포함 PNG(960x540)로 저장(기본 끔, 투명 배경 출력을 보여 줄 때만 켠다)
public sealed class DemoCaptureOptions
{
    public const string OutputArgument = "-capture-out";
    public const string SecondsArgument = "-capture-seconds";
    public const string FpsArgument = "-capture-fps";
    public const string RecordingArgument = "-capture-recording";
    public const string LoopArgument = "-capture-loop";
    public const string LossArgument = "-capture-loss";
    public const string FilterArgument = "-capture-filter";
    public const string SpoutArgument = "-capture-spout";
    public const string LiveArgument = "-capture-live";
    public const string AlphaArgument = "-capture-alpha";

    private const float DefaultSeconds = 30f;
    private const float DefaultFps = 30f;
    private const float MaxFps = 60f;

    private DemoCaptureOptions(
        string outputFolder, float seconds, float fps, string recordingFileName, bool? loop, float? lossPercent, bool? filterEnabled,
        bool sendsSpout, bool usesLiveInput, bool savesAlpha)
    {
        OutputFolder = outputFolder;
        Seconds = seconds;
        Fps = fps;
        RecordingFileName = recordingFileName;
        Loop = loop;
        LossPercent = lossPercent;
        FilterEnabled = filterEnabled;
        SendsSpout = sendsSpout;
        UsesLiveInput = usesLiveInput;
        SavesAlpha = savesAlpha;
    }

    public string OutputFolder { get; }
    public bool IsEnabled => OutputFolder != null;
    public float Seconds { get; }
    public float Fps { get; }
    public bool SendsSpout { get; }
    public bool UsesLiveInput { get; }
    public bool SavesAlpha { get; }

    // 아래 값이 null이면 씬에 저장된 설정을 그대로 쓴다.
    public string RecordingFileName { get; }
    public bool? Loop { get; }
    public float? LossPercent { get; }
    public bool? FilterEnabled { get; }

    // 잘못된 값은 조용히 무시하지 않고 ArgumentException으로 알린다.
    public static DemoCaptureOptions Parse(string[] arguments)
    {
        if (arguments == null) throw new ArgumentNullException(nameof(arguments));

        string outputFolder = Value(arguments, OutputArgument);
        // 캡처를 켜지 않은 실행은 다른 인자를 검사하지 않아 일반 실행에 영향이 없다.
        if (outputFolder == null) return new DemoCaptureOptions(null, DefaultSeconds, DefaultFps, null, null, null, null, false, false, false);

        float seconds = ReadFloat(arguments, SecondsArgument, DefaultSeconds, 0f, float.MaxValue);
        float fps = ReadFloat(arguments, FpsArgument, DefaultFps, 0f, MaxFps);
        string recording = Value(arguments, RecordingArgument);
        bool? loop = ReadSwitch(arguments, LoopArgument);
        float? loss = HasArgument(arguments, LossArgument) ? ReadLossPercent(arguments) : (float?)null;
        bool? filter = ReadSwitch(arguments, FilterArgument);
        bool sendsSpout = ReadSwitch(arguments, SpoutArgument) ?? false;
        bool usesLiveInput = ReadSwitch(arguments, LiveArgument) ?? false;
        bool savesAlpha = ReadSwitch(arguments, AlphaArgument) ?? false;
        // 실시간 입력에는 재생할 녹화가 없으므로 재생 인자를 함께 주면 의도가 모호해 거부한다.
        bool hasReplayArguments = recording != null || loop.HasValue || loss.HasValue;
        if (usesLiveInput && hasReplayArguments)
            throw new ArgumentException($"{LiveArgument} 1은 녹화 재생 인자(-capture-recording/-loop/-loss)와 함께 쓸 수 없습니다.");
        return new DemoCaptureOptions(outputFolder, seconds, fps, recording, loop, loss, filter, sendsSpout, usesLiveInput, savesAlpha);
    }

    private static bool HasArgument(string[] arguments, string name) => Array.IndexOf(arguments, name) >= 0;

    private static string Value(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments, name);
        if (index < 0) return null;

        // 값 자리에 다음 인자(-로 시작)가 오면 값이 빠진 것으로 본다.
        bool hasValue = index + 1 < arguments.Length &&
                        !string.IsNullOrWhiteSpace(arguments[index + 1]) &&
                        !arguments[index + 1].StartsWith("-", StringComparison.Ordinal);
        if (!hasValue) throw new ArgumentException($"{name} 뒤에 값이 없습니다.");
        return arguments[index + 1];
    }

    // 범위는 (exclusiveMin, inclusiveMax]로 검사한다.
    private static float ReadFloat(string[] arguments, string name, float fallback, float exclusiveMin, float inclusiveMax)
    {
        string text = Value(arguments, name);
        if (text == null) return fallback;

        bool isNumber = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && !float.IsNaN(value);
        bool isInRange = isNumber && value > exclusiveMin && value <= inclusiveMax;
        if (!isInRange) throw new ArgumentException($"{name} 값 '{text}'이(가) 허용 범위({exclusiveMin}, {inclusiveMax}]를 벗어났습니다.");
        return value;
    }

    // 손실은 0%도 허용하므로 0 이상 ~ 최대 비율 이하로 따로 검사한다.
    private static float ReadLossPercent(string[] arguments)
    {
        string text = Value(arguments, LossArgument);
        bool isNumber = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && !float.IsNaN(value);
        bool isInRange = isNumber && value >= 0f && value <= FacialMocapLossSimulator.MaxLossPercent;
        if (!isInRange) throw new ArgumentException($"{LossArgument} 값 '{text}'은(는) 0~{FacialMocapLossSimulator.MaxLossPercent} 사이여야 합니다.");
        return value;
    }

    private static bool? ReadSwitch(string[] arguments, string name)
    {
        string text = Value(arguments, name);
        if (text == null) return null;
        if (text == "1") return true;
        if (text == "0") return false;
        throw new ArgumentException($"{name} 값은 0 또는 1이어야 합니다: '{text}'");
    }
}
