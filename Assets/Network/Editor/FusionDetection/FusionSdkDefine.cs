using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

// Git에서 제외된 선택 SDK(Photon Fusion, MediaPipe)는 새로 받은 저장소에는 없다.
// SDK 폴더가 있을 때만 Assets/csc.rsp에 정의를 넣어 그 SDK를 쓰는 코드를 컴파일한다.
// 별도 어셈블리라 다른 스크립트 오류와 무관하게 컴파일된다. 단 SDK를 지운 뒤에는 정의가 남아 오류가 날 수 있어 Assets/csc.rsp를 직접 지운다.
// csc.rsp는 기기마다 다르므로 Git에서 제외한다.
// ponytail: 이름은 처음 만든 Fusion 기준이다. README·여러 파일이 이 이름을 가리켜 그대로 둔다.
[InitializeOnLoad]
internal static class FusionSdkDefine
{
    internal const string DefineSymbol = "PROJECT_VIRTUAL_FUSION";
    internal const string MediaPipeDefineSymbol = "PROJECT_VIRTUAL_MEDIAPIPE";
    private const string ResponseFilePath = "Assets/csc.rsp";

    // (SDK 폴더, 정의, 켤 때 안내, 끌 때 안내)
    private static readonly (string folder, string symbol, string onMessage, string offMessage)[] Sdks =
    {
        ("Assets/Photon/Fusion", DefineSymbol,
            "Fusion SDK를 찾아 네트워크 코드를 켭니다.",
            "Fusion SDK가 없어 네트워크 코드를 끕니다. README의 Fusion 임포트 안내를 따르면 자동으로 켜집니다."),
        ("Packages/com.github.homuler.mediapipe", MediaPipeDefineSymbol,
            "MediaPipe 패키지를 찾아 웹캠 얼굴 추적 코드를 켭니다.",
            "MediaPipe 패키지가 없어 웹캠 얼굴 추적 코드를 끕니다. 릴리스 묶음을 Packages/com.github.homuler.mediapipe에 풀면 켜집니다."),
    };

    static FusionSdkDefine()
    {
        List<string> lines = File.Exists(ResponseFilePath) ? File.ReadAllLines(ResponseFilePath).ToList() : new List<string>();
        bool changed = false;
        foreach (var sdk in Sdks)
        {
            string defineLine = "-define:" + sdk.symbol;
            bool hasSdk = Directory.Exists(sdk.folder);
            if (hasSdk == lines.Contains(defineLine)) continue;

            // 다른 컴파일 옵션은 남기고 이 정의 줄만 넣거나 뺀다.
            if (hasSdk) lines.Add(defineLine);
            else lines.Remove(defineLine);
            changed = true;
            Debug.Log($"[FusionSdkDefine] {(hasSdk ? sdk.onMessage : sdk.offMessage)}");
        }

        if (!changed) return;

        bool isEmpty = lines.All(string.IsNullOrWhiteSpace);
        if (isEmpty) File.Delete(ResponseFilePath);
        else File.WriteAllLines(ResponseFilePath, lines);

        // 도메인 로드 중 가져오기를 피하려고 다음 에디터 갱신 때 다시 컴파일한다.
        EditorApplication.delayCall += () =>
        {
            AssetDatabase.Refresh();
            CompilationPipeline.RequestScriptCompilation();
        };
    }
}
