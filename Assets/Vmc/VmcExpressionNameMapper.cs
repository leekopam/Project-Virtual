public static class VmcExpressionNameMapper
{
    public static bool TryMap(string sourceName, out string vmcName)
    {
        switch (sourceName)
        {
            case "あ": vmcName = "A"; return true;
            case "い": vmcName = "I"; return true;
            case "う": vmcName = "U"; return true;
            case "え": vmcName = "E"; return true;
            case "お": vmcName = "O"; return true;
            case "ウィンク": vmcName = "Blink_L"; return true;
            case "ウィンク右": vmcName = "Blink_R"; return true;
            case "笑い": vmcName = "Joy"; return true;
            case "怒り": vmcName = "Angry"; return true;
            case "困る": vmcName = "Sorrow"; return true;
            // ARKit 이름 체계 아바타: MMD 표와 같은 의미의 표정만 VRM 기본 표정으로 보낸다(좌우가 합쳐진 표정은 왼쪽 값만).
            case "jawOpen": vmcName = "A"; return true;
            case "mouthLowerDownLeft": vmcName = "I"; return true;
            case "mouthFunnel": vmcName = "U"; return true;
            case "mouthUpperUpLeft": vmcName = "E"; return true;
            case "mouthPucker": vmcName = "O"; return true;
            case "eyeBlinkLeft": vmcName = "Blink_L"; return true;
            case "eyeBlinkRight": vmcName = "Blink_R"; return true;
            case "mouthSmileLeft": vmcName = "Joy"; return true;
            case "browDownLeft": vmcName = "Angry"; return true;
            case "browInnerUp": vmcName = "Sorrow"; return true;
            default:
                vmcName = null;
                return false;
        }
    }
}
