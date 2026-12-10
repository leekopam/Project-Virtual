using System.Globalization;

// 녹화 파일 한 줄 = "수신 경과 시각(ms)\t원본 패킷". 같은 입력을 다시 재생하기 위한 형식이다.
public static class FacialMocapRecordingFormat
{
    private const char Separator = '\t';

    public static bool TryFormatLine(long elapsedMilliseconds, string packet, out string line)
    {
        line = null;
        bool isWritable = elapsedMilliseconds >= 0 &&
                          !string.IsNullOrEmpty(packet) &&
                          packet.IndexOfAny(new[] { Separator, '\r', '\n' }) < 0;
        if (!isWritable) return false;

        line = elapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + Separator + packet;
        return true;
    }

    public static bool TryParseLine(string line, out long elapsedMilliseconds, out string packet)
    {
        elapsedMilliseconds = 0;
        packet = null;
        if (string.IsNullOrEmpty(line)) return false;

        int separatorIndex = line.IndexOf(Separator);
        bool hasPacket = separatorIndex > 0 && separatorIndex < line.Length - 1;
        if (!hasPacket) return false;

        bool hasValidTime = long.TryParse(
                                line.Substring(0, separatorIndex),
                                NumberStyles.None,
                                CultureInfo.InvariantCulture,
                                out elapsedMilliseconds);
        if (!hasValidTime) return false;

        packet = line.Substring(separatorIndex + 1);
        return true;
    }
}
