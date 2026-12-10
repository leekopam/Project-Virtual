using System;
using System.Globalization;

// iFacialMocap 표정 항목("이름-값") 해석. 공식 명세상 값 범위는 0~100이다.
public static class FacialMocapBlendShapeParser
{
    public const float MaxWeight = 100f;

    public static bool TryParse(string entry, out string name, out float weight)
    {
        name = null;
        if (!TryParse(entry.AsSpan(), out ReadOnlySpan<char> nameSpan, out weight)) return false;

        name = nameSpan.ToString();
        return true;
    }

    // 패킷마다 호출되는 경로라 이름을 문자열로 만들지 않고 구간으로 돌려준다.
    public static bool TryParse(ReadOnlySpan<char> entry, out ReadOnlySpan<char> name, out float weight)
    {
        name = ReadOnlySpan<char>.Empty;
        weight = 0f;
        if (entry.IsWhiteSpace() || entry.IndexOf('#') >= 0) return false;

        // 이름에 '-'가 없으므로 마지막 구분자를 기준으로 나눈다.
        int separatorIndex = entry.LastIndexOf('-');
        if (separatorIndex <= 0 || separatorIndex >= entry.Length - 1) return false;

        if (!float.TryParse(
                entry.Slice(separatorIndex + 1),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out float parsed))
        {
            return false;
        }

        name = entry.Slice(0, separatorIndex);
        weight = parsed < 0f ? 0f : (parsed > MaxWeight ? MaxWeight : parsed);
        return true;
    }
}
