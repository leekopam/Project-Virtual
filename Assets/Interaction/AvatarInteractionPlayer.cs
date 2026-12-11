using UnityEngine;

// 상호작용 하나를 재생한다: 소품(공·손)을 머리 기준으로 움직이고, 반응 표정을 애니메이터 표정 층에 섞는다.
// 머리 뼈 위치가 확정된 뒤 소품을 붙이도록 애니메이터·VRM보다 늦게 실행한다.
// 원격 화면에서는 애니메이터가 꺼져 있어 표정 층이 쓰이지 않고, 반응 표정은 호스트가 보낸 프레임으로 보인다.
[DefaultExecutionOrder(iFacialMocapAnimator.ExecutionOrder + 50)]
public sealed class AvatarInteractionPlayer : MonoBehaviour
{
    private const string ReactionLayerName = FacialMocapExpressionLayers.ReactionLayer;
    // 화면 옆에서 날아오게 얼굴 옆·약간 앞에서 출발한다(정면 클로즈업 카메라 뒤에서 출발하면 비행이 안 보인다).
    private const float ThrowStartDistance = 0.25f;  // 얼굴 앞 거리(m)
    private const float ThrowStartSide = 1.1f;
    private const float ThrowStartHeight = 0.25f;
    private const float ThrowArcHeight = 0.25f;
    private const float ThrowBallDiameter = 0.09f;
    private const float HitAboveHead = 0.07f;   // 머리 뼈는 목 쪽이라 이마 높이로 올린다
    private const float HitFrontOfHead = 0.11f; // 머리 안쪽이 아니라 이마 앞을 맞힌다
    private const float FallSeconds = 0.6f;
    private const float FallGravity = 9.8f;
    private const float FallBackSpeed = 0.6f;
    private const float PetHandHeight = 0.15f;
    private const float PetHandSwing = 0.07f;
    private const float PetStrokesPerSecond = 1.5f;
    private static readonly Vector3 PetHandScale = new Vector3(0.12f, 0.04f, 0.15f);
    private static readonly Color BallColor = new Color(1f, 0.55f, 0.2f);
    private static readonly Color HandColor = new Color(1f, 0.85f, 0.75f);
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private const string PropShaderName = "Sprites/Default"; // 빌드에 항상 포함되는 조명 없는 셰이더(소품이 역광에서 어둡게 보이지 않게)
    private static Material propMaterial;

    public iFacialMocapAnimator animator;
    [Tooltip("비어 있으면 애니메이터의 머리 뼈를 씁니다.")]
    public Transform headBone;

    private AvatarInteractionSpec current;
    private float startTime;
    private Transform prop;
    private Vector3 throwStart;
    private Vector3 hitPoint;

    public bool IsPlaying => current != null;
    public int PlayCount { get; private set; }

    // 재생 중에 다시 불리면 처음부터 다시 재생한다.
    public void Play(AvatarInteractionKind kind)
    {
        Transform head = ResolveHead();
        if (head == null)
        {
            Debug.LogWarning("[Interaction] 머리 뼈가 없어 상호작용을 재생하지 않습니다.");
            return;
        }

        Stop();
        current = AvatarInteractions.Get(kind);
        startTime = Time.time;
        PlayCount++;

        hitPoint = HitPoint(head); // 첫 프레임에 비행이 이미 끝났어도 맞는 위치가 정해져 있게 한다
        throwStart = head.position + AvatarRoot.forward * ThrowStartDistance + AvatarRoot.right * ThrowStartSide + Vector3.up * ThrowStartHeight;
        prop = CreateProp(kind);
        if (animator != null)
            animator.ExpressionLayers.Set(ReactionLayerName, current.ReactionWeights, 0f);
    }

    private void LateUpdate()
    {
        if (current == null) return;

        float elapsed = Time.time - startTime;
        AvatarInteractionState state = AvatarInteractions.Evaluate(current, elapsed);
        if (animator != null) animator.ExpressionLayers.SetBlend(ReactionLayerName, state.ReactionBlend);
        if (!state.IsActive)
        {
            Stop();
            return;
        }

        Transform head = ResolveHead();
        if (head != null && prop != null) MoveProp(head, elapsed, state.PropProgress);
    }

    private Transform AvatarRoot => animator != null ? animator.transform : transform;

    private void OnDisable()
    {
        Stop();
    }

    private void MoveProp(Transform head, float elapsed, float progress)
    {
        if (current.Kind == AvatarInteractionKind.Pet)
        {
                        float swing = Mathf.Sin(elapsed * PetStrokesPerSecond * 2f * Mathf.PI) * PetHandSwing;
            prop.position = head.position + Vector3.up * PetHandHeight + AvatarRoot.right * swing;
            prop.rotation = AvatarRoot.rotation;
            prop.gameObject.SetActive(progress < 1f);
            return;
        }

        if (progress < 1f)
        {
            // 출발점 → 이마로 포물선 비행. 맞는 위치는 매 프레임 머리를 따라간다.
            hitPoint = HitPoint(head);
            Vector3 position = Vector3.Lerp(throwStart, hitPoint, progress);
            position.y += ThrowArcHeight * 4f * progress * (1f - progress);
            prop.position = position;
            return;
        }

        // 맞은 뒤에는 뒤로 튕기며 떨어진다.
        float t = elapsed - current.PropSeconds;
        Vector3 back = (throwStart - hitPoint).normalized;
        prop.position = hitPoint + back * (FallBackSpeed * t) + Vector3.down * (0.5f * FallGravity * t * t);
        prop.gameObject.SetActive(t < FallSeconds);
    }

    private Vector3 HitPoint(Transform head)
    {
        return head.position + Vector3.up * HitAboveHead + AvatarRoot.forward * HitFrontOfHead;
    }

    private Transform CreateProp(AvatarInteractionKind kind)
    {
        var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = kind == AvatarInteractionKind.Pet ? "InteractionHand" : "InteractionBall";
        DestroyForCurrentMode(visual.GetComponent<Collider>()); // 시간표로 움직이므로 물리 충돌을 쓰지 않는다
        visual.transform.localScale = kind == AvatarInteractionKind.Pet ? PetHandScale : Vector3.one * ThrowBallDiameter;
        visual.transform.position = throwStart;
        // 공유 머티리얼을 복제하지 않고 색만 바꾼다(소품마다 머티리얼이 새로 생기는 누수 방지).
        Renderer propRenderer = visual.GetComponent<Renderer>();
        propRenderer.sharedMaterial = PropMaterial(propRenderer.sharedMaterial);
        var colorBlock = new MaterialPropertyBlock();
        colorBlock.SetColor(ColorProperty, kind == AvatarInteractionKind.Pet ? HandColor : BallColor);
        propRenderer.SetPropertyBlock(colorBlock);
        return visual.transform;
    }

    // 재생 중인 상호작용을 끝내고 소품을 지운다.
    public void Stop()
    {
        if (prop != null) DestroyForCurrentMode(prop.gameObject);
        prop = null;
        current = null;
        if (animator != null) animator.ExpressionLayers.SetBlend(ReactionLayerName, 0f);
    }

    // 소품 공용 머티리얼. 셰이더를 못 찾으면 기본 머티리얼을 그대로 쓴다.
    private static Material PropMaterial(Material fallback)
    {
        if (propMaterial != null) return propMaterial;

        Shader shader = Shader.Find(PropShaderName);
        if (shader == null) return fallback;
        propMaterial = new Material(shader) { name = "InteractionProp" };
        return propMaterial;
    }

    // 에디트 모드(테스트)에서는 Destroy를 쓸 수 없어 즉시 삭제한다.
    private static void DestroyForCurrentMode(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }

    private Transform ResolveHead()
    {
        if (headBone != null) return headBone;
        return animator != null ? animator.headBone : null;
    }
}
