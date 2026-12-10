using System;
using UnityEngine;

// 네트워크 전송용 표정 프레임 양자화(PRD 3단계 형식).
// [표정 52개 × 1바이트(0~100 → 0~255)] + [머리·왼눈·오른눈 각 3축 × 2바이트(0.01도 단위, 리틀 엔디언)] = 70바이트
public static class FacialMocapFrameCodec
{
    // Fusion 네트워크 배열 용량에 상수가 필요해 표 크기를 상수로 둔다(표와 일치는 테스트로 확인).
    public const int WeightCount = 52;
    public const int AngleCount = 9;
    private const int BytesPerAngle = 2;
    public const int FrameSize = WeightCount + AngleCount * BytesPerAngle;

    private const float ByteMax = 255f;
    private const float AngleScale = 100f;
    private const float AngleLimitDegrees = short.MaxValue / AngleScale;

    // weights는 FacialMocapArKitNames.Ordered 순서의 0~100 값이다.
    public static void Encode(float[] weights, FacialMocapRigAngles angles, byte[] destination)
    {
        RequireLength(weights, WeightCount, nameof(weights));
        RequireLength(destination, FrameSize, nameof(destination));

        for (int index = 0; index < WeightCount; index++)
            destination[index] = EncodeWeight(weights[index]);

        int offset = WeightCount;
        offset = WriteVector(destination, offset, angles.Head);
        offset = WriteVector(destination, offset, angles.LeftEye);
        WriteVector(destination, offset, angles.RightEye);
    }

    // 받은 프레임은 신뢰 경계 밖 데이터이므로 길이가 맞지 않으면 버린다.
    public static bool TryDecode(byte[] source, float[] weights, out FacialMocapRigAngles angles)
    {
        angles = default;
        RequireLength(weights, WeightCount, nameof(weights));
        bool isWholeFrame = source != null && source.Length == FrameSize;
        if (!isWholeFrame) return false;

        for (int index = 0; index < WeightCount; index++)
            weights[index] = source[index] * FacialMocapBlendShapeParser.MaxWeight / ByteMax;

        int offset = WeightCount;
        Vector3 head = ReadVector(source, ref offset);
        Vector3 leftEye = ReadVector(source, ref offset);
        Vector3 rightEye = ReadVector(source, ref offset);
        angles = new FacialMocapRigAngles(head, leftEye, rightEye);
        return true;
    }

    private static byte EncodeWeight(float weight)
    {
        float normalized = Mathf.Clamp(weight, 0f, FacialMocapBlendShapeParser.MaxWeight) / FacialMocapBlendShapeParser.MaxWeight;
        return (byte)Mathf.RoundToInt(normalized * ByteMax);
    }

    private static int WriteVector(byte[] destination, int offset, Vector3 degrees)
    {
        offset = WriteAngle(destination, offset, degrees.x);
        offset = WriteAngle(destination, offset, degrees.y);
        return WriteAngle(destination, offset, degrees.z);
    }

    private static int WriteAngle(byte[] destination, int offset, float degrees)
    {
        float clamped = Mathf.Clamp(degrees, -AngleLimitDegrees, AngleLimitDegrees);
        short quantized = (short)Mathf.RoundToInt(clamped * AngleScale);
        destination[offset] = (byte)(quantized & 0xFF);
        destination[offset + 1] = (byte)((quantized >> 8) & 0xFF);
        return offset + BytesPerAngle;
    }

    private static Vector3 ReadVector(byte[] source, ref int offset)
    {
        float x = ReadAngle(source, ref offset);
        float y = ReadAngle(source, ref offset);
        float z = ReadAngle(source, ref offset);
        return new Vector3(x, y, z);
    }

    private static float ReadAngle(byte[] source, ref int offset)
    {
        short quantized = (short)(source[offset] | (source[offset + 1] << 8));
        offset += BytesPerAngle;
        return quantized / AngleScale;
    }

    private static void RequireLength<T>(T[] array, int length, string parameterName)
    {
        if (array == null) throw new ArgumentNullException(parameterName);
        if (array.Length != length)
            throw new ArgumentException($"길이는 {length}이어야 합니다(현재 {array.Length}).", parameterName);
    }
}
