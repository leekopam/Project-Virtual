# Project-Virtual

iPhone의 iFacialMocap 앱으로 캡처한 표정·머리·눈 움직임을 Unity 아바타에 실시간으로 적용하는 프로젝트입니다. 최종 목표는 떨어진 PC들이 같은 아바타를 보며 함께 조작하는 원격 협업 버추얼 방송의 축소판입니다. 호스트(퍼포머 PC)가 보정·필터까지 마친 표정을 Photon Fusion 2로 시청 클라이언트에 보내고, 어느 클라이언트에서든 카메라를 바꿀 수 있습니다.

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
    Applier --> Net["FacialMocapNetworkAvatar<br/>70바이트 프레임"]
    Net -- "Photon Fusion 2 (Host)" --> Remote["시청 클라이언트<br/>같은 필터로 적용"]
    Director["FacialMocapCameraDirector<br/>카메라 번호(호스트 소유)"] -.-> Rig["FacialMocapCameraRig<br/>Cinemachine 3대"]
```

- `Assets/FacialMocap`: 수신 → 해석 → 보정 → 필터 → 적용. 해석·필터·녹화 형식은 Unity 객체 없이 테스트할 수 있는 순수 코드입니다.
- `Assets/Vmc`: 적용된 표정·회전을 VMC 프로토콜(OSC)로 다른 프로그램에 보냅니다.
- `Assets/Network`: Fusion 세션, 표정 프레임 동기화, 화면 통계, 원격 카메라 전환. Fusion SDK가 있을 때만 컴파일됩니다(아래 "Photon Fusion 2 SDK").
- 표정 이름은 기본으로 ARKit 52개 이름(`eyeBlinkLeft`, `jawOpen` 등, Perfect Sync VRM)을 씁니다. MMD 변환 모델은 `iFacialMocapAnimator`의 `Expression Naming`을 `MmdPreset`으로 바꿉니다.
- 머리 회전 기본값(`Rotation Multiplier` (1, 1, 1))과 눈 좌우 교환(`Swap Left Right Eye` 켜짐)은 고개·눈이 모두 퍼포머와 같은 쪽으로 움직이는 기준입니다(실기기 수신값으로 확인, 모델 화면 확인은 VRM 선정 후). 모델 뼈 축이 달라 반대로 움직이면 해당 축만 -1로 바꿉니다.
- 입력이 1초(`signalTimeout`) 동안 없으면 마지막 자세를 놓고 기본 자세로 부드럽게 돌아가며, 그동안 자동 깜빡임과 호흡을 켭니다.

## 실행 방법

1. Unity 2022.3.62f3으로 프로젝트를 엽니다.
2. `Assets/Scenes/main.unity`를 엽니다. 아바타 모델은 저장소에 없으므로 직접 넣고 `iFacialMocapAnimator`를 붙입니다(아래 "Git에 포함하지 않는 로컬 에셋").
3. 입력을 고릅니다. `iFacialMocapAnimator`의 `Packet Source`에 둘 중 하나를 연결합니다.
   - 실시간: `UDPReceiver`. iPhone과 PC를 같은 공유기에 연결하고, `UDPReceiver`의 iPhone IP 칸(`iPhoneIPAddress`)에 iPhone IP를 넣으면 송신 시작 요청을 자동으로 보냅니다.
   - 녹화 재생: `FacialMocapPacketReplayer`. `Recordings/` 폴더의 파일 이름을 지정합니다. iPhone 없이 시연·검토할 수 있습니다.
4. Play를 누릅니다. 정면을 보고 `iFacialMocapAnimator` 인스펙터의 "현재 자세 보정"으로 머리 기준점을 맞춥니다.

### 녹화

`FacialMocapPacketRecorder`를 씬에 두고 `Receiver`에 `UDPReceiver`를 연결합니다. `Record On Start`를 켜거나 컴포넌트 메뉴의 "녹화 시작/녹화 중지"를 씁니다. 커밋용 30초 샘플은 `Auto Stop Seconds`를 30으로 두면 자동으로 멈춥니다(0이면 직접 멈출 때까지 녹화). 파일은 프로젝트 루트 `Recordings/`에 `수신 경과 시각(ms)<탭>원본 패킷` 한 줄 형식으로 저장됩니다. 이 폴더는 Git에서 제외되며 `Recordings/sample.txt`만 커밋 대상입니다. 샘플 녹화는 실기기로 녹화한 뒤 추가할 예정이라 아직 없습니다. 그때까지 재생기는 직접 녹화한 파일 이름을 지정해 씁니다.

### 떨림 제거 조절

`iFacialMocapAnimator`의 "떨림 제거 (One Euro 필터)"에서 조절합니다.

- `Min Cutoff Hz`: 낮출수록 가만히 있을 때 떨림이 줄고, 반응이 느려집니다.
- `Beta`: 높일수록 빠른 움직임의 지연이 줄어듭니다.
- `Enable Filter`를 끄면 필터 없이 받은 값을 그대로 적용합니다. 필터 전후를 나란히 비교하려면 아바타를 하나 복제해 한쪽만 끄고, 두 아바타의 `Packet Source`에 같은 `FacialMocapPacketReplayer`를 연결합니다.

## 테스트

Unity Test Runner의 EditMode에서 `Assets/FacialMocap/Editor/Tests`, `Assets/Vmc/Editor/Tests`, `Assets/Network/Editor`를 실행합니다. 명령줄 실행:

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

SDK가 없으면 `Assets/Network`의 Fusion 코드는 컴파일에서 빠지므로, 새로 받은 저장소도 오류 없이 열립니다. SDK를 임포트하면 `FusionSdkDefine`이 `Assets/csc.rsp`(Git 제외)에 `PROJECT_VIRTUAL_FUSION` 정의를 넣어 자동으로 켭니다. SDK를 지운 뒤 컴파일 오류가 나면 `Assets/csc.rsp`를 지웁니다.

### 네트워크 동기화 확인 (모델 없이)

`FacialMocapNetworkSmokeBuilder`가 머리 상자와 `jawOpen` 표정 하나만 있는 대체 아바타, 카메라 3대, 머리 좌우 ±20도·입 벌림이 반복되는 합성 녹화로 확인용 빌드를 만듭니다. 에디터에서는 `Tools > Project-Virtual > 네트워크 확인 씬 만들기`로 같은 씬을 열어 Play 할 수 있습니다.

- 화면 왼쪽 위: 지연(RTT), 송수신 대역폭(10초 평균), 손실률. `F1`로 숨김
- `1`·`2`·`3`: 정면 클로즈업·상반신·전신 카메라. 어느 창에서 눌러도 모든 창이 바뀌고, 나중에 들어온 창도 같은 카메라로 시작합니다.
- 실행 인자: `-fusion-mode client`(시청 클라이언트), `-mocap-source live`(호스트가 녹화 대신 iPhone 실시간 수신), `-smoke-loss 10`(입력 구간 손실 모의), `-smoke-seconds N`(N초 뒤 종료), `-smoke-camera-cycle N`(N초마다 카메라 전환 요청)
- 로그(`[NetSmoke]`)에는 화면 표시 값과 받은 머리 각도, 프레임당 최대 머리 변화, 카메라 번호가 2초마다 찍힙니다.

```powershell
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe" -batchmode -nographics -projectPath . -executeMethod FacialMocapNetworkSmokeBuilder.Build -smoke-output C:\Temp\NetworkSmoke
```

```powershell
Start-Process C:\Temp\NetworkSmoke\NetworkSmoke.exe "-batchmode -nographics -smoke-seconds 40 -logFile host.log"; Start-Sleep 8; & C:\Temp\NetworkSmoke\NetworkSmoke.exe -batchmode -nographics -fusion-mode client -smoke-seconds 30 -logFile client.log
```

iPhone·노트북으로 지연을 재려면 PC에서 `NetworkSmoke.exe -mocap-source live`, 노트북에서 `NetworkSmoke.exe -fusion-mode client`를 창 모드로 실행하고, 120fps 이상 카메라로 얼굴과 노트북 화면의 입 상자를 함께 찍습니다.

### 측정 결과 (2026-12-10, 같은 PC에서 확인용 빌드)

| 항목 | 조건 | 결과 | PRD 기준 |
|---|---|---|---|
| 동기화 | 합성 입력 머리 ±20도 | 클라이언트 수신 ±17~18도(필터 적용) | 통과 |
| RTT | Photon 클라우드 경유 | 1~24ms | 참고값(캡처→화면 지연은 카메라 측정 예정) |
| 대역폭 | 호스트 송신, 클라이언트 2대 접속, 10초 평균 | 약 1.45KB/s | 5KB/s 이하 통과 |
| 손실 내성 | 입력 구간 손실 0%·10%, 고정 시드 | 프레임당 최대 머리 변화 0.360도 → 0.478도(1.33배) | 1.5배 이하 통과 |
| 카메라 전환 | 클라이언트 1대가 6초마다 요청, 1대는 중간 접속 | 세 창 모두 같은 번호, 중간 접속 창도 호스트 번호로 시작 | 통과 |

## Git에 포함하지 않는 로컬 에셋

- `Assets/MMD4Mecanim`: 배포자가 공개 저장소 재배포를 금지한 변환 도구
- `Assets/Model`: 모델 원본, 변환 모델, 텍스처와 애니메이션
- `Assets/Materials`: MMD4Mecanim이 모델 변환 중 생성한 머티리얼
- `Assets/YYB Hatsune Miku_default_1.0ver*`: YYB 미쿠 PMX와 MMD4Mecanim 변환 결과
- `Recordings/`: 표정 패킷 녹화 파일(`sample.txt` 제외)
- `Assets/Photon`: Photon Fusion 2 SDK(재배포 조건 미확인, 로컬 임포트)
- `PhotonAppSettings.asset`: Photon App ID 설정(공개 저장소 노출 방지)

YYB 미쿠는 원본 배포본의 Readme와 이용 규약을 로컬에서 보관하고 준수해야 합니다. 현재 저장소에는 원본 이용 규약이 포함되어 있지 않으므로 모델과 변환 결과를 재배포하지 않습니다.
