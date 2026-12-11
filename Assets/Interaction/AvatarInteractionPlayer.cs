using System.Collections.Generic;
using UnityEngine;

// 상호작용을 재생한다: 소품(음식·손)을 머리 기준으로 움직이고, 반응 표정을 애니메이터 표정 층에 섞는다.
// 던진 소품이 맞으면 머리가 밀렸다 돌아오고(넉백), 맞은 자리에 작은 별 조각이 튄다.
// 여러 번 요청하면 동시에 재생한다(최대 MaxRuns개). 반응 표정 모양은 가장 최근 상호작용, 세기는 재생 중인 것 중 가장 센 값을 따른다.
// 머리 뼈 위치가 확정된 뒤 소품을 붙이도록 애니메이터·VRM보다 늦게 실행한다.
// 원격 화면에서는 애니메이터가 꺼져 있어 표정 층이 쓰이지 않고, 반응 표정은 호스트가 보낸 프레임으로 보인다.
[DefaultExecutionOrder(iFacialMocapAnimator.ExecutionOrder + 50)]
public sealed class AvatarInteractionPlayer : MonoBehaviour
{
    public const string ThrowPropName = "InteractionProp";
    public const string HandPropName = "InteractionHand";
    public const string HitBurstName = "InteractionHitBurst";
    public const int MaxRuns = 3; // 던지기 4개 × 3 = 화면 소품 최대 12개

    private const string ReactionLayerName = FacialMocapExpressionLayers.ReactionLayer;
    // 화면 옆에서 날아오게 얼굴 옆·약간 앞에서 출발한다(정면 클로즈업 카메라 뒤에서 출발하면 비행이 안 보인다).
    private const float ThrowStartDistance = 0.25f;  // 얼굴 앞 거리(m)
    private const float ThrowStartSide = 1.1f;
    private const float ThrowStartHeight = 0.25f;
    private const float ThrowStartHeightStep = 0.08f; // 연달아 던질 때 출발 높이를 번갈아 바꾼다
    private const float ThrowArcHeight = 0.25f;
    private const float ThrowBallDiameter = 0.09f;
    private const float ThrowPropSize = 0.11f;        // 음식 모델의 가장 긴 변(m)
    private const float ThrowSpinDegreesPerSecond = 540f;
    private const float HitAboveHead = 0.07f;   // 머리 뼈는 목 쪽이라 이마 높이로 올린다
    private const float HitFrontOfHead = 0.11f; // 머리 안쪽이 아니라 이마 앞을 맞힌다
    private const float HitSpread = 0.04f;      // 날아온 쪽으로 맞는 위치를 조금 비켜 소품끼리 겹치지 않게 한다
    private const float FallSeconds = 0.6f;
    private const float FallGravity = 9.8f;
    private const float FallBackSpeed = 0.6f;
    private const float PetHandHeight = 0.15f;
    private const float PetHandSwing = 0.07f;
    private const float PetStrokesPerSecond = 1.5f;
    private static readonly Vector3 PetHandScale = new Vector3(0.12f, 0.04f, 0.15f);
    private static readonly Color BallColor = new Color(1f, 0.55f, 0.2f);
    private static readonly Color HandColor = new Color(1f, 0.85f, 0.75f);
    // 맞은 자리의 별 조각: 8개가 0.28초 동안 사방으로 퍼지며 작아진다(Warudo 피격 파티클과 같은 역할).
    private const int BurstPartCount = 8;
    private const float BurstSeconds = 0.28f;
    private const float BurstSpeed = 0.6f;
    private const float BurstPartSize = 0.022f;
    private static readonly Color BurstColor = new Color(1f, 0.93f, 0.5f);
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private const string PrimitiveShaderName = "Sprites/Default"; // 빌드에 항상 포함되는 조명 없는 셰이더(소품이 역광에서 어둡게 보이지 않게)
    private const string PropFolder = "InteractionProps";              // Resources 아래 음식 모델(Kenney Food Kit, CC0)
    private const string PropMaterialPath = "InteractionPropMaterial"; // 음식 모델 공용 조명 없는 머티리얼
    private static Material primitiveMaterial;
    private static Material foodMaterial;
    private static GameObject[] propCatalog;

    public iFacialMocapAnimator animator;
    [Tooltip("비어 있으면 애니메이터의 머리 뼈를 씁니다.")]
    public Transform headBone;

    // 재생 중인 상호작용 하나. 소품별 출발점·맞는 위치·회전을 따로 가진다.
    private sealed class Run
    {
        public readonly AvatarInteractionSpec Spec;
        public readonly float StartTime;
        public readonly Transform[] Props;
        public readonly Vector3[] Starts;
        public readonly Vector3[] HitPoints;
        public readonly float[] Sides; // 날아오는 쪽: 오른쪽 1, 왼쪽 -1
        public readonly bool[] HasHit; // 맞는 순간 별 조각을 한 번만 띄우기 위한 표시
        public readonly int Seed;

        public Run(AvatarInteractionSpec spec, float startTime, int seed)
        {
            Spec = spec;
            StartTime = startTime;
            Seed = seed;
            HasHit = new bool[spec.PropCount];
            Props = new Transform[spec.PropCount];
            Starts = new Vector3[spec.PropCount];
            HitPoints = new Vector3[spec.PropCount];
            Sides = new float[spec.PropCount];
        }
    }

    // 맞은 자리에서 퍼지는 별 조각 묶음.
    private sealed class Burst
    {
        public readonly Transform[] Parts = new Transform[BurstPartCount];
        public readonly Vector3[] Directions = new Vector3[BurstPartCount];
        public Vector3 Origin;
        public float StartTime;
    }

    private readonly List<Run> runs = new List<Run>();
    private readonly List<Burst> bursts = new List<Burst>();

    // 지난 프레임에 머리에 더한 넉백. 다른 스크립트가 이번 프레임에 머리를 다시 쓰지 않았으면 되돌려 누적을 막는다.
    private Transform knockedHead;
    private Quaternion headBeforeKnock;
    private Quaternion headAfterKnock;
    private Quaternion currentKnock = Quaternion.identity; // 이번 프레임 넉백 회전. 맞는 위치도 밀린 이마를 따라가게 쓴다.

    public bool IsPlaying => runs.Count > 0;
    public int PlayCount { get; private set; }

    public int SpawnedPropCount
    {
        get
        {
            int count = 0;
            foreach (Run run in runs)
            foreach (Transform prop in run.Props)
                if (prop != null) count++;
            return count;
        }
    }

    // 로컬 단축키용: 재생 횟수를 시드로 쓴다.
    public void Play(AvatarInteractionKind kind)
    {
        Play(kind, PlayCount);
    }

    // 시드가 같으면 같은 소품이 같은 순서로 나온다(원격 화면은 호스트와 같은 순번을 시드로 쓴다).
    public void Play(AvatarInteractionKind kind, int seed)
    {
        Transform head = ResolveHead();
        if (head == null)
        {
            Debug.LogWarning("[Interaction] 머리 뼈가 없어 상호작용을 재생하지 않습니다.");
            return;
        }

        if (runs.Count >= MaxRuns) EndRun(0); // 가장 오래된 상호작용부터 지운다

        var run = new Run(AvatarInteractions.Get(kind), Time.time, seed);
        int[] picks = AvatarInteractions.PickProps(seed, run.Spec.PropCount, PropCatalog().Length);
        for (int i = 0; i < run.Props.Length; i++)
        {
            run.Sides[i] = AvatarInteractions.ThrowSide(seed, i);
            run.HitPoints[i] = HitPoint(head, run.Sides[i]); // 첫 프레임에 비행이 이미 끝났어도 맞는 위치가 정해져 있게 한다
            run.Starts[i] = head.position + AvatarRoot.forward * ThrowStartDistance + AvatarRoot.right * (ThrowStartSide * run.Sides[i])
                + Vector3.up * (ThrowStartHeight + (i % 2) * ThrowStartHeightStep);
            run.Props[i] = kind == AvatarInteractionKind.Pet ? CreateHandProp() : CreateThrowProp(picks.Length > 0 ? picks[i] : -1);
            run.Props[i].position = run.Starts[i];
            run.Props[i].gameObject.SetActive(false); // 출발 시각이 되면 보인다
        }

        runs.Add(run);
        PlayCount++;
        // 표정 모양만 바꾸고 세기는 유지한다(연달아 눌러도 앞 소품이 맞는 동안 놀란 표정이 끊기지 않게).
        if (animator != null)
            animator.ExpressionLayers.Set(ReactionLayerName, run.Spec.ReactionWeights, animator.ExpressionLayers.BlendOf(ReactionLayerName));
    }

    private void LateUpdate()
    {
        RestoreHeadKnock();
        if (runs.Count == 0 && bursts.Count == 0) return;

        Transform head = ResolveHead();
        float reactionBlend = 0f;
        Vector3 knock = Vector3.zero;
        for (int r = runs.Count - 1; r >= 0; r--)
        {
            Run run = runs[r];
            float elapsed = Time.time - run.StartTime;
            AvatarInteractionState state = AvatarInteractions.Evaluate(run.Spec, elapsed);
            reactionBlend = Mathf.Max(reactionBlend, state.ReactionBlend);
            if (!state.IsActive)
            {
                EndRun(r);
                continue;
            }

            knock += AvatarInteractions.HeadKnock(run.Spec, run.Seed, elapsed);
        }

        if (head != null)
        {
            // 머리를 먼저 밀어 두어야 소품이 밀린 이마를 따라간다.
            ApplyHeadKnock(head, AvatarInteractions.ClampKnock(knock));
            foreach (Run run in runs)
                for (int i = 0; i < run.Props.Length; i++)
                    if (run.Props[i] != null) MoveProp(run, i, head, Time.time - run.StartTime);
        }

        UpdateBursts();
        if (animator != null) animator.ExpressionLayers.SetBlend(ReactionLayerName, reactionBlend);
    }

    // 아바타 축 기준으로 머리를 돌린다. 애니메이터가 매 프레임 머리 각도를 새로 쓰므로 그 위에 더해진다.
    private void ApplyHeadKnock(Transform head, Vector3 knockDegrees)
    {
        currentKnock = Quaternion.identity;
        if (knockDegrees == Vector3.zero) return;

        Transform root = AvatarRoot;
        currentKnock = Quaternion.AngleAxis(knockDegrees.y, root.up)
            * Quaternion.AngleAxis(knockDegrees.x, root.right)
            * Quaternion.AngleAxis(knockDegrees.z, root.forward);
        knockedHead = head;
        headBeforeKnock = head.localRotation;
        head.rotation = currentKnock * head.rotation;
        headAfterKnock = head.localRotation;
    }

    // 원격 화면처럼 새 프레임이 없어 머리를 다시 쓰지 않는 경우, 지난 넉백을 빼 원래 각도로 돌린다.
    private void RestoreHeadKnock()
    {
        currentKnock = Quaternion.identity;
        if (knockedHead == null) return;

        bool headUnchangedSinceKnock = knockedHead.localRotation == headAfterKnock;
        if (headUnchangedSinceKnock) knockedHead.localRotation = headBeforeKnock;
        knockedHead = null;
    }

    private Transform AvatarRoot => animator != null ? animator.transform : transform;

    private void OnDisable()
    {
        Stop();
    }

    private void MoveProp(Run run, int index, Transform head, float elapsed)
    {
        Transform prop = run.Props[index];
        float propElapsed = elapsed - index * run.Spec.PropInterval;
        float progress = AvatarInteractions.PropProgress(run.Spec, index, elapsed);
        if (propElapsed < 0f)
        {
            prop.gameObject.SetActive(false); // 아직 출발 전
            return;
        }

        if (run.Spec.Kind == AvatarInteractionKind.Pet)
        {
            float swing = Mathf.Sin(propElapsed * PetStrokesPerSecond * 2f * Mathf.PI) * PetHandSwing;
            prop.position = head.position + Vector3.up * PetHandHeight + AvatarRoot.right * swing;
            prop.rotation = AvatarRoot.rotation;
            prop.gameObject.SetActive(progress < 1f);
            return;
        }

        // 날아가는 동안 굴러가듯 회전한다.
        prop.rotation = Quaternion.Euler(propElapsed * ThrowSpinDegreesPerSecond, propElapsed * ThrowSpinDegreesPerSecond * 0.6f, 0f);
        if (progress < 1f)
        {
            // 출발점 → 이마로 포물선 비행. 맞는 위치는 매 프레임 머리를 따라간다.
            run.HitPoints[index] = HitPoint(head, run.Sides[index]);
            Vector3 position = Vector3.Lerp(run.Starts[index], run.HitPoints[index], progress);
            position.y += ThrowArcHeight * 4f * progress * (1f - progress);
            prop.position = position;
            prop.gameObject.SetActive(true);
            return;
        }

        // 맞은 뒤에는 뒤로 튕기며 떨어진다.
        if (!run.HasHit[index])
        {
            run.HasHit[index] = true;
            SpawnBurst(run.HitPoints[index]);
        }

        float t = propElapsed - run.Spec.PropSeconds;
        Vector3 back = (run.Starts[index] - run.HitPoints[index]).normalized;
        prop.position = run.HitPoints[index] + back * (FallBackSpeed * t) + Vector3.down * (0.5f * FallGravity * t * t);
        prop.gameObject.SetActive(t < FallSeconds);
    }

    private void SpawnBurst(Vector3 origin)
    {
        var burst = new Burst { Origin = origin, StartTime = Time.time };
        Transform root = AvatarRoot;
        for (int i = 0; i < BurstPartCount; i++)
        {
            float angle = i * 2f * Mathf.PI / BurstPartCount;
            // 얼굴 앞 평면으로 퍼지고 카메라 쪽으로 조금 튀어나온다.
            burst.Directions[i] = (root.right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle) + root.forward * 0.3f).normalized;
            burst.Parts[i] = CreatePrimitiveProp(HitBurstName, Vector3.one * BurstPartSize, BurstColor);
            burst.Parts[i].position = origin;
        }

        bursts.Add(burst);
    }

    private void UpdateBursts()
    {
        for (int b = bursts.Count - 1; b >= 0; b--)
        {
            Burst burst = bursts[b];
            float t = Time.time - burst.StartTime;
            if (t >= BurstSeconds)
            {
                EndBurst(b);
                continue;
            }

            float scale = BurstPartSize * (1f - t / BurstSeconds);
            for (int i = 0; i < BurstPartCount; i++)
            {
                if (burst.Parts[i] == null) continue; // 장면 전환 등으로 밖에서 지워진 조각
                burst.Parts[i].position = burst.Origin + burst.Directions[i] * (BurstSpeed * t);
                burst.Parts[i].localScale = Vector3.one * scale;
            }
        }
    }

    private void EndBurst(int index)
    {
        foreach (Transform part in bursts[index].Parts)
            if (part != null) DestroyForCurrentMode(part.gameObject);
        bursts.RemoveAt(index);
    }

    private Vector3 HitPoint(Transform head, float side)
    {
        Vector3 offset = Vector3.up * HitAboveHead + AvatarRoot.forward * HitFrontOfHead + AvatarRoot.right * (HitSpread * side);
        return head.position + currentKnock * offset; // 머리 뼈(목 쪽)를 중심으로 밀린 이마 위치
    }

    // 음식 모델을 하나 만든다. 회전 중심이 모델 가운데가 되도록 빈 부모 아래에 둔다. 모델이 없으면 주황색 공을 쓴다.
    private static Transform CreateThrowProp(int catalogIndex)
    {
        GameObject[] catalog = PropCatalog();
        if (catalogIndex < 0 || catalogIndex >= catalog.Length)
            return CreatePrimitiveProp(ThrowPropName, Vector3.one * ThrowBallDiameter, BallColor);

        var holder = new GameObject(ThrowPropName).transform;
        GameObject model = Instantiate(catalog[catalogIndex], holder);
        Material material = PropMaterial();
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        foreach (Renderer modelRenderer in renderers)
        {
            if (material == null) break;
            var materials = new Material[modelRenderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            modelRenderer.sharedMaterials = materials;
        }
        foreach (Collider modelCollider in model.GetComponentsInChildren<Collider>())
            DestroyForCurrentMode(modelCollider); // 시간표로 움직이므로 물리 충돌을 쓰지 않는다

        FitToSize(model.transform, renderers, ThrowPropSize);
        return holder;
    }

    // 모델 크기가 제각각이라 가장 긴 변을 size로 맞추고, 중심을 부모 원점에 둔다.
    private static void FitToSize(Transform model, Renderer[] renderers, float size)
    {
        if (renderers.Length == 0) return;

        Bounds bounds = WorldBounds(renderers);
        float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (longest > 0f) model.localScale *= size / longest;
        model.position -= WorldBounds(renderers).center - model.parent.position;
    }

    private static Bounds WorldBounds(Renderer[] renderers)
    {
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static Transform CreateHandProp()
    {
        return CreatePrimitiveProp(HandPropName, PetHandScale, HandColor);
    }

    private static Transform CreatePrimitiveProp(string name, Vector3 scale, Color color)
    {
        var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = name;
        DestroyForCurrentMode(visual.GetComponent<Collider>());
        visual.transform.localScale = scale;
        // 공유 머티리얼을 복제하지 않고 색만 바꾼다(소품마다 머티리얼이 새로 생기는 누수 방지).
        Renderer propRenderer = visual.GetComponent<Renderer>();
        propRenderer.sharedMaterial = PrimitiveMaterial(propRenderer.sharedMaterial);
        var colorBlock = new MaterialPropertyBlock();
        colorBlock.SetColor(ColorProperty, color);
        propRenderer.SetPropertyBlock(colorBlock);
        return visual.transform;
    }

    // 재생 중인 상호작용을 모두 끝내고 소품을 지운다.
    public void Stop()
    {
        for (int r = runs.Count - 1; r >= 0; r--) EndRun(r);
        for (int b = bursts.Count - 1; b >= 0; b--) EndBurst(b);
        RestoreHeadKnock();
        if (animator != null) animator.ExpressionLayers.SetBlend(ReactionLayerName, 0f);
    }

    private void EndRun(int index)
    {
        Run run = runs[index];
        foreach (Transform prop in run.Props)
            if (prop != null) DestroyForCurrentMode(prop.gameObject);
        runs.RemoveAt(index);
    }

    // 이름순으로 정렬해 어느 PC에서든 같은 순번이 같은 모델을 가리키게 한다.
    public static GameObject[] PropCatalog()
    {
        if (propCatalog != null) return propCatalog;

        propCatalog = Resources.LoadAll<GameObject>(PropFolder);
        System.Array.Sort(propCatalog, (a, b) => string.CompareOrdinal(a.name, b.name));
        Debug.Log($"[Interaction] 던지기 소품 {propCatalog.Length}종을 불러왔습니다.");
        return propCatalog;
    }

    public static Material PropMaterial()
    {
        if (foodMaterial == null) foodMaterial = Resources.Load<Material>(PropMaterialPath);
        return foodMaterial;
    }

    // 공·손 공용 머티리얼. 셰이더를 못 찾으면 기본 머티리얼을 그대로 쓴다.
    private static Material PrimitiveMaterial(Material fallback)
    {
        if (primitiveMaterial != null) return primitiveMaterial;

        Shader shader = Shader.Find(PrimitiveShaderName);
        if (shader == null) return fallback;
        primitiveMaterial = new Material(shader) { name = "InteractionPrimitive" };
        return primitiveMaterial;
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
