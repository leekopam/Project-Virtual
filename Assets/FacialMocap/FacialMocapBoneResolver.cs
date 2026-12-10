using System.Linq;
using UnityEngine;

// 연결 대상이 비어 있을 때 캐릭터 계층에서 얼굴 메쉬와 뼈를 찾는다.
public static class FacialMocapBoneResolver
{
    public static SkinnedMeshRenderer FindFaceMesh(Component root)
    {
        var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (renderers.Length == 0) return null;

        // 쉐이프키가 가장 많은 렌더러를 얼굴로 간주한다.
        var best = renderers.OrderByDescending(r => r.sharedMesh.blendShapeCount).First();
        Debug.Log($"[자동 연결] 얼굴 메쉬: {best.name}");
        return best;
    }

    public static Transform FindHeadBone(Component root)
    {
        Animator anim = root.GetComponent<Animator>();
        Transform headBone = anim != null && anim.isHuman
            ? anim.GetBoneTransform(HumanBodyBones.Head)
            : null;

        // Animator가 없으면 이름으로 검색한다.
        if (headBone == null)
        {
            headBone = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.ToLower().Contains("head") && !t.name.ToLower().Contains("mesh"));
        }

        if (headBone != null) Debug.Log($"[자동 연결] 머리 뼈: {headBone.name}");
        return headBone;
    }

    public static Transform FindEyeBone(Component root, bool isLeft)
    {
        Animator anim = root.GetComponent<Animator>();
        Transform eyeBone = anim != null && anim.isHuman
            ? anim.GetBoneTransform(isLeft ? HumanBodyBones.LeftEye : HumanBodyBones.RightEye)
            : null;

        if (eyeBone == null)
        {
            eyeBone = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => IsEyeBoneName(t.name, isLeft));
        }

        if (eyeBone != null)
            Debug.Log($"[자동 연결] {(isLeft ? "왼쪽" : "오른쪽")} 눈 뼈: {eyeBone.name}");
        return eyeBone;
    }

    public static bool IsEyeBoneName(string boneName, bool isLeft)
    {
        string normalizedName = new string(boneName.Where(char.IsLetter).ToArray()).ToLowerInvariant();

        if (isLeft)
        {
            return normalizedName.Contains("lefteye") ||
                   normalizedName.Contains("eyeleft") ||
                   normalizedName.EndsWith("leye") ||
                   normalizedName.EndsWith("eyel") ||
                   normalizedName.Contains("왼쪽눈") ||
                   normalizedName.Contains("左目");
        }

        return normalizedName.Contains("righteye") ||
               normalizedName.Contains("eyeright") ||
               normalizedName.EndsWith("reye") ||
               normalizedName.EndsWith("eyer") ||
               normalizedName.Contains("오른쪽눈") ||
               normalizedName.Contains("右目");
    }
}
