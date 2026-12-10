using System;
using UnityEngine;

// 표정·머리·눈 떨림 제거 필터 설정. 값의 소유자는 FacialMocap 도메인이다.
[Serializable]
public sealed class FacialMocapSmoothingSettings
{
    [Tooltip("끄면 필터 없이 받은 값을 그대로 적용한다(같은 녹화로 필터 전후를 나란히 비교할 때 사용).")]
    public bool enableFilter = true;

    [Tooltip("정지 상태의 차단 주파수(Hz). 낮을수록 떨림이 줄고 반응이 느려진다.")]
    [Min(0.01f)]
    public float minCutoffHz = 1.5f;

    [Tooltip("움직임 속도에 따른 차단 주파수 증가량. 높을수록 빠른 움직임의 지연이 줄어든다.")]
    [Min(0f)]
    public float beta = 0.02f;
}
