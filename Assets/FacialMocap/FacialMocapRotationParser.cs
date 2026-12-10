using System;
using System.Globalization;
using UnityEngine;

public static class FacialMocapRotationParser
{
    private const char AxisSeparator = ',';

    public static bool TryParseEuler(string value, out Vector3 euler)
    {
        return TryParseEuler(value.AsSpan(), out euler);
    }

    // "x,y,z[,...]"의 앞 3개 값을 읽는다. 패킷마다 호출되므로 문자열을 나누지 않고 구간만 읽는다.
    public static bool TryParseEuler(ReadOnlySpan<char> value, out Vector3 euler)
    {
        euler = Vector3.zero;
        if (!TryReadAxis(ref value, out float x) ||
            !TryReadAxis(ref value, out float y) ||
            !TryReadAxis(ref value, out float z))
        {
            return false;
        }

        euler = new Vector3(x, y, z);
        return true;
    }

    // 맨 앞 값 하나를 읽고, 남은 구간을 구분자 뒤로 옮긴다.
    private static bool TryReadAxis(ref ReadOnlySpan<char> remaining, out float axis)
    {
        int separatorIndex = remaining.IndexOf(AxisSeparator);
        ReadOnlySpan<char> token = separatorIndex >= 0 ? remaining.Slice(0, separatorIndex) : remaining;
        remaining = separatorIndex >= 0 ? remaining.Slice(separatorIndex + 1) : ReadOnlySpan<char>.Empty;
        return float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out axis);
    }
}
