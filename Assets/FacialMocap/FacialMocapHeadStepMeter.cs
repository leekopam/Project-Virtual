using UnityEngine;

// 손실 내성 기준(PRD 3단계)의 비교 지표: 프레임 사이 머리 회전 변화의 최댓값(도).
// 아바타 적용(iFacialMocapAnimator) 뒤에 재야 하므로 실행 순서를 더 늦게 둔다.
[DefaultExecutionOrder(iFacialMocapAnimator.ExecutionOrder + 100)]
public sealed class FacialMocapHeadStepMeter : MonoBehaviour
{
    [Tooltip("측정할 머리 뼈")]
    public Transform head;

    private Quaternion previousRotation;
    private bool hasPrevious;

    public float MaxStepDegrees { get; private set; }
    public int SampleCount { get; private set; }

    private void LateUpdate()
    {
        if (head == null) return;

        Sample(head.localRotation);
    }

    private void OnDisable()
    {
        if (SampleCount > 0)
            Debug.Log($"[HeadStep] 프레임당 최대 머리 각도 변화 {MaxStepDegrees:F3}도 ({SampleCount}프레임)");
    }

    public void Sample(Quaternion rotation)
    {
        if (hasPrevious)
        {
            float step = Quaternion.Angle(previousRotation, rotation);
            if (step > MaxStepDegrees) MaxStepDegrees = step;
            SampleCount++;
        }

        previousRotation = rotation;
        hasPrevious = true;
    }

    [ContextMenu("측정값 초기화")]
    public void ResetMeasurement()
    {
        MaxStepDegrees = 0f;
        SampleCount = 0;
        hasPrevious = false;
    }
}
