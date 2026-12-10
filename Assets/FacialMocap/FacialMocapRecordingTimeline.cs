using System;
using System.Collections.Generic;

// 녹화된 패킷을 경과 시각에 맞춰 꺼낸다. 프레임 사이에 여러 패킷이 지나가면 가장 최근 것만 쓴다(실시간 수신 버퍼와 같은 규칙).
public sealed class FacialMocapRecordingTimeline
{
    private readonly List<long> times = new List<long>();
    private readonly List<string> packets = new List<string>();
    private int nextIndex;

    private FacialMocapRecordingTimeline()
    {
    }

    public int PacketCount => packets.Count;
    public int SkippedLineCount { get; private set; }
    public bool IsFinished => nextIndex >= packets.Count;

    // 형식이 틀리거나 시각이 거꾸로 가는 줄은 건너뛰고 개수를 남긴다.
    public static FacialMocapRecordingTimeline Parse(IEnumerable<string> lines)
    {
        if (lines == null) throw new ArgumentNullException(nameof(lines));

        var timeline = new FacialMocapRecordingTimeline();
        foreach (string line in lines)
        {
            bool isValid = FacialMocapRecordingFormat.TryParseLine(line, out long time, out string packet);
            bool isInOrder = timeline.times.Count == 0 || time >= timeline.times[timeline.times.Count - 1];
            if (!isValid || !isInOrder)
            {
                timeline.SkippedLineCount++;
                continue;
            }

            timeline.times.Add(time);
            timeline.packets.Add(packet);
        }

        return timeline;
    }

    public bool TryAdvance(long elapsedMilliseconds, out string packet)
    {
        packet = null;
        while (nextIndex < packets.Count && times[nextIndex] <= elapsedMilliseconds)
        {
            packet = packets[nextIndex];
            nextIndex++;
        }

        return packet != null;
    }

    public void Rewind()
    {
        nextIndex = 0;
    }
}
