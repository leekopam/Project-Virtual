using System.Collections.Generic;
using UnityEngine;

// 마이크 립싱크(uLipSync) 결과를 애니메이터의 립싱크 표정 층에 넣는다.
// uLipSync는 오디오 스레드가 아니라 메인 스레드 Update에서 이벤트를 보내므로 여기서 바로 값만 받아 둔다.
public sealed class BroadcastLipSync : MonoBehaviour
{
    private const string LayerName = FacialMocapExpressionLayers.LipSyncLayer;

    public iFacialMocapAnimator animator;
    public uLipSync.uLipSync lipSync;
    [Tooltip("iPhone 입력을 받는 중일 때 립싱크를 섞는 비율. 0이면 iPhone 입 값만 씁니다.")]
    [Range(0f, 1f)] public float mixWhileReceiving;

    private readonly Dictionary<string, float> weights = new Dictionary<string, float>();

    public float LastVolume { get; private set; }
    public string LastPhoneme { get; private set; } = "";

    private void OnEnable()
    {
        if (lipSync == null)
        {
            Debug.LogWarning("[LipSync] uLipSync가 연결되지 않아 립싱크를 쓰지 않습니다.");
            return;
        }

        lipSync.onLipSyncUpdate.AddListener(OnLipSyncUpdate);
    }

    private void OnDisable()
    {
        if (lipSync != null) lipSync.onLipSyncUpdate.RemoveListener(OnLipSyncUpdate);
        if (animator != null) animator.ExpressionLayers.SetBlend(LayerName, 0f);
    }

    private void OnLipSyncUpdate(uLipSync.LipSyncInfo info)
    {
        if (animator == null) return;

        LastVolume = info.volume;
        LastPhoneme = info.phoneme ?? "";
        LipSyncVowels.ToWeights(info.phonemeRatios, info.volume, weights);
        float blend = LipSyncVowels.LayerBlend(animator.FaceTrackingWeight, mixWhileReceiving, info.volume);
        animator.ExpressionLayers.Set(LayerName, weights, blend);
    }
}
