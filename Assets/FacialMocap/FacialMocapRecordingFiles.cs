using System;
using System.IO;
using UnityEngine;

// 녹화 파일 위치: 프로젝트 루트의 Recordings 폴더(Git 제외, 샘플만 커밋).
public static class FacialMocapRecordingFiles
{
    private const string FolderName = "Recordings";

    public static string Folder => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", FolderName);

    // 폴더 밖 경로를 막기 위해 파일 이름만 받아 Recordings 안의 경로로 만든다.
    public static string ResolvePath(string fileName)
    {
        return Path.Combine(Folder, Path.GetFileName(fileName ?? string.Empty));
    }

    // 잘못된 이름·권한·디스크 문제처럼 사용자에게 알리고 넘어갈 파일 접근 실패인지 판단한다.
    public static bool IsFileAccessError(Exception exception)
    {
        return exception is IOException ||
               exception is UnauthorizedAccessException ||
               exception is ArgumentException ||
               exception is NotSupportedException;
    }
}
