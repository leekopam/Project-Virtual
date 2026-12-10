using System;

// 캘리브레이션 진행·저장·불러오기 상태 문구를 모은다. 인스펙터 표시 전용이다.
public sealed class FacialMocapCalibrationStatus
{
    private const string TimeFormat = "yyyy-MM-dd HH:mm:ss.fff";

    public string Status { get; private set; } = "미보정";
    public string LastCalibratedAt { get; private set; } = "보정 기록 없음";
    public string SaveStatus { get; private set; } = "저장 기록 없음";
    public string LastSavedAt { get; private set; } = "저장 기록 없음";
    public string LoadStatus { get; private set; } = "불러오기 기록 없음";
    public string LastLoadedAt { get; private set; } = "불러오기 기록 없음";

    public void NoteRequested()
    {
        Status = "보정 요청됨";
    }

    public void NoteCalibrated()
    {
        Status = "보정 완료";
        LastCalibratedAt = Now();
    }

    public void NoteFailed(string reason)
    {
        Status = $"보정 실패: {reason}";
    }

    public void NoteReset()
    {
        Status = "기본값 복원 완료";
    }

    public void NoteSaved(string profileName)
    {
        SaveStatus = $"저장 완료: {profileName}";
        LastSavedAt = Now();
    }

    public void NoteSaveFailed(string message)
    {
        SaveStatus = $"저장 실패: {message}";
    }

    public void NoteSavedValueMissing(string profileName)
    {
        LoadStatus = $"저장값 없음: {profileName}";
    }

    public void NoteLoaded(string profileName)
    {
        Status = "저장값 적용 완료";
        LoadStatus = $"불러오기 완료: {profileName}";
        LastLoadedAt = Now();
    }

    public void NoteLoadFailed(string message)
    {
        LoadStatus = $"불러오기 실패: {message}";
    }

    private static string Now()
    {
        return DateTime.Now.ToString(TimeFormat);
    }
}
