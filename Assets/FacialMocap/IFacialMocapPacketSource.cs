using System;

// 표정 패킷 공급원. 실시간 UDP 수신과 녹화 재생을 같은 적용 파이프라인에 꽂기 위한 교체 지점이다.
public interface IFacialMocapPacketSource
{
    event Action<string> OnDataReceived;

    bool IsReceivingPackets { get; }
}
