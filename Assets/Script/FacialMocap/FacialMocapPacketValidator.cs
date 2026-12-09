using System;

public static class FacialMocapPacketValidator
{
    public static bool IsValid(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.Contains("|"))
            return false;

        string[] values = text.Split('|');
        foreach (string value in values)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;

            int headIndex = value.IndexOf("head#", StringComparison.Ordinal);
            if (headIndex >= 0 && headIndex + 5 < value.Length)
                return true;

            if (FacialMocapBlendShapeParser.TryParse(value, out _, out _))
                return true;
        }

        return false;
    }
}
