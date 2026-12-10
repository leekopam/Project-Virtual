# Project-Virtual

iPhone의 iFacialMocap 앱으로 캡처한 표정·머리·눈 움직임을 Unity 아바타에 실시간으로 적용하는 프로젝트입니다. 최종 목표는 떨어진 PC들이 같은 아바타를 보며 함께 조작하는 원격 협업 버추얼 방송의 축소판입니다(Photon Fusion 2 동기화는 다음 단계).

## 구조

```mermaid
flowchart LR
    iPhone["iPhone<br/>iFacialMocap"] -- "UDP 49983" --> Receiver["UDPReceiver<br/>수신·진단"]
    Replayer["FacialMocapPacketReplayer<br/>녹화 재생"] -.-> Source
    Receiver --> Source(("IFacialMocapPacketSource"))
    Receiver -.-> Recorder["FacialMocapPacketRecorder<br/>Recordings/ 기록"]
    Source --> Tracker["FacialMocapPoseTracker<br/>패킷 해석"]
    Tracker --> Animator["iFacialMocapAnimator<br/>보정·목표값 계산"]
    Animator --> Applier["FacialMocapRigApplier<br/>One Euro 필터·적용"]
    Applier --> Avatar["얼굴 메시<br/>머리·눈 뼈"]
    Animator --> Vmc["VmcOscSender<br/>VMC 송신(선택)"]
```

- `Assets/FacialMocap`: 수신 → 해석 → 보정 → 필터 → 적용. 해석·필터·녹화 형식은 Unity 객체 없이 테스트할 수 있는 순수 코드입니다.
- `Assets/Vmc`: 적용된 표정·회전을 VMC 프로토콜(OSC)로 다른 프로그램에 보냅니다.
- 입력이 1초(`signalTimeout`) 동안 없으면 마지막 자세를 놓고 기본 자세로 부드럽게 돌아가며, 그동안 자동 깜빡임과 호흡을 켭니다.

## 실행 방법

1. Unity 2022.3.62f3으로 프로젝트를 엽니다.
2. `Assets/Scenes/main.unity`를 엽니다. 아바타 모델은 저장소에 없으므로 직접 넣고 `iFacialMocapAnimator`를 붙입니다(아래 "Git에 포함하지 않는 로컬 에셋").
3. 입력을 고릅니다. `iFacialMocapAnimator`의 `Packet Source`에 둘 중 하나를 연결합니다.
   - 실시간: `UDPReceiver`. iPhone과 PC를 같은 공유기에 연결하고, `UDPReceiver`의 iPhone IP 칸(`iPhoneIPAddress`)에 iPhone IP를 넣으면 송신 시작 요청을 자동으로 보냅니다.
   - 녹화 재생: `FacialMocapPacketReplayer`. `Recordings/` 폴더의 파일 이름을 지정합니다. iPhone 없이 시연·검토할 수 있습니다.
4. Play를 누릅니다. 정면을 보고 `iFacialMocapAnimator` 인스펙터의 "현재 자세 보정"으로 머리 기준점을 맞춥니다.

### 녹화

`FacialMocapPacketRecorder`를 씬에 두고 `Receiver`에 `UDPReceiver`를 연결합니다. `Record On Start`를 켜거나 컴포넌트 메뉴의 "녹화 시작/녹화 중지"를 씁니다. 파일은 프로젝트 루트 `Recordings/`에 `수신 경과 시각(ms)<탭>원본 패킷` 한 줄 형식으로 저장됩니다. 이 폴더는 Git에서 제외되며 `Recordings/sample.txt`만 커밋 대상입니다. 샘플 녹화는 실기기로 녹화한 뒤 추가할 예정이라 아직 없습니다. 그때까지 재생기는 직접 녹화한 파일 이름을 지정해 씁니다.

### 떨림 제거 조절

`iFacialMocapAnimator`의 "떨림 제거 (One Euro 필터)"에서 조절합니다.

- `Min Cutoff Hz`: 낮출수록 가만히 있을 때 떨림이 줄고, 반응이 느려집니다.
- `Beta`: 높일수록 빠른 움직임의 지연이 줄어듭니다.
- 필터 전후 비교가 필요하면 같은 녹화 파일을 재생하면서 `Min Cutoff Hz`를 매우 크게(예: 1000) 바꾸면 필터가 사실상 꺼집니다.

## 테스트

Unity Test Runner의 EditMode에서 `Assets/FacialMocap/Editor/Tests`, `Assets/Vmc/Editor/Tests`를 실행합니다. 명령줄 실행:

```powershell
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults TestResults.xml
```

UniGLTF·UniVRM에 포함된 일부 테스트는 외부 테스트 모델 폴더가 없어 실패합니다. 이 프로젝트 코드의 테스트와는 무관합니다.

## 로컬 도구 설치

MMD 모델 변환에는 `MMD4Mecanim Beta 2020/01/05`를 사용합니다.

1. [Stereoarts 공식 배포 페이지](https://stereoarts.jp/)에서 `MMD4Mecanim_Beta_20200105.zip`을 내려받습니다.
2. 압축 파일의 `MMD4Mecanim.unitypackage`를 Unity 프로젝트에 임포트합니다.
3. 배포자의 재배포 금지 조건에 따라 `Assets/MMD4Mecanim`은 Git에 포함하지 않습니다.

MMD 모델과 모션을 사용하기 전에 각 배포자의 이용 규약을 반드시 확인해야 합니다.

### Photon Fusion 2 SDK (3단계 동기화)

1. Photon 대시보드에서 `photon-fusion-2.1.4-stable` Unity 패키지를 내려받아 임포트합니다(`Assets/Photon`, Git 제외).
2. 대시보드에서 Fusion App ID를 발급해 `PhotonAppSettings.asset`에 넣습니다. 이 파일은 App ID 노출을 막기 위해 Git에서 제외됩니다.

### 네트워크 동기화 확인 (모델 없이)

`FacialMocapNetworkSmokeBuilder`가 머리 뼈만 있는 대체 아바타와 머리가 좌우 ±20도로 흔들리는 합성 녹화로 확인용 빌드를 만듭니다. 호스트와 클라이언트를 띄우면 클라이언트 로그(`[NetSmoke]`)에 받은 머리 각도와 RTT가 2초마다 찍힙니다.

```powershell
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe" -batchmode -nographics -projectPath . -executeMethod FacialMocapNetworkSmokeBuilder.Build -smoke-output C:\Temp\NetworkSmoke
```

```powershell
Start-Process C:\Temp\NetworkSmoke\NetworkSmoke.exe "-batchmode -nographics -smoke-seconds 40 -logFile host.log"; Start-Sleep 8; & C:\Temp\NetworkSmoke\NetworkSmoke.exe -batchmode -nographics -fusion-mode client -smoke-seconds 30 -logFile client.log
```

## Git에 포함하지 않는 로컬 에셋

- `Assets/MMD4Mecanim`: 배포자가 공개 저장소 재배포를 금지한 변환 도구
- `Assets/Model`: 모델 원본, 변환 모델, 텍스처와 애니메이션
- `Assets/Materials`: MMD4Mecanim이 모델 변환 중 생성한 머티리얼
- `Assets/YYB Hatsune Miku_default_1.0ver*`: YYB 미쿠 PMX와 MMD4Mecanim 변환 결과
- `Recordings/`: 표정 패킷 녹화 파일(`sample.txt` 제외)
- `Assets/Photon`: Photon Fusion 2 SDK(재배포 조건 미확인, 로컬 임포트)
- `PhotonAppSettings.asset`: Photon App ID 설정(공개 저장소 노출 방지)

YYB 미쿠는 원본 배포본의 Readme와 이용 규약을 로컬에서 보관하고 준수해야 합니다. 현재 저장소에는 원본 이용 규약이 포함되어 있지 않으므로 모델과 변환 결과를 재배포하지 않습니다.
