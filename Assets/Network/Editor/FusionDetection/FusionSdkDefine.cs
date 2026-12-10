using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

// Photon Fusion SDK는 Git에서 제외되어 있어, 새로 받은 저장소에는 없다.
// SDK 폴더가 있을 때만 Assets/csc.rsp에 PROJECT_VIRTUAL_FUSION 정의를 넣어 네트워크 코드를 컴파일한다.
// 별도 어셈블리라 다른 스크립트 오류와 무관하게 컴파일된다. 단 SDK를 지운 뒤에는 정의가 남아 오류가 날 수 있어 Assets/csc.rsp를 직접 지운다.
// csc.rsp는 기기마다 다르므로 Git에서 제외한다.
[InitializeOnLoad]
internal static class FusionSdkDefine
{
    internal const string DefineSymbol = "PROJECT_VIRTUAL_FUSION";
    private const string SdkFolder = "Assets/Photon/Fusion";
    private const string ResponseFilePath = "Assets/csc.rsp";
    private const string DefineLine = "-define:" + DefineSymbol;

    static FusionSdkDefine()
    {
        bool hasSdk = Directory.Exists(SdkFolder);
        List<string> lines = File.Exists(ResponseFilePath) ? File.ReadAllLines(ResponseFilePath).ToList() : new List<string>();
        bool hasDefine = lines.Contains(DefineLine);
        if (hasSdk == hasDefine) return;

        // 다른 컴파일 옵션은 남기고 이 정의 줄만 넣거나 뺀다.
        if (hasSdk) lines.Add(DefineLine);
        else lines.Remove(DefineLine);
        bool isEmpty = lines.All(string.IsNullOrWhiteSpace);
        if (isEmpty) File.Delete(ResponseFilePath);
        else File.WriteAllLines(ResponseFilePath, lines);

        Debug.Log(hasSdk
            ? "[FusionSdkDefine] Fusion SDK를 찾아 네트워크 코드를 켭니다."
            : "[FusionSdkDefine] Fusion SDK가 없어 네트워크 코드를 끕니다. README의 Fusion 임포트 안내를 따르면 자동으로 켜집니다.");
        // 도메인 로드 중 가져오기를 피하려고 다음 에디터 갱신 때 다시 컴파일한다.
        EditorApplication.delayCall += () =>
        {
            AssetDatabase.Refresh();
            CompilationPipeline.RequestScriptCompilation();
        };
    }
}
