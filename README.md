# Project-Virtual

iPhone으로 찍은 표정을 VRM 아바타에 실시간으로 옮기고, 떨어진 PC와 방송 앱에서도 같은 모습으로 보여 주는 1인 버추얼 방송 도구입니다.

홀로그램 공연용 모션 캡처 보정 도구 [Unity_Fbx2VMD](https://github.com/Ricopam/Unity_Fbx2VMD)를 만들면서 모션 캡처에 관심이 생겼고, 그 연장선에서 실시간 얼굴 캡처로 움직이는 버추얼 방송 도구를 직접 만들어 보았습니다.

- 흐름: 입력 → 품질 보정 → 원격 동기화 → 방송 송출
- 개발 환경: Unity 2022.3, UniVRM 1.0, Photon Fusion 2, Cinemachine 3

## 시연 영상

- 입력부터 방송 송출까지 네 단계를 순서대로 담은 영상입니다.
- 비교 장면은 같은 표정 녹화를 다시 재생해 조건만 바꿔 찍었고, 화면의 수치는 그 재생에서 측정한 값입니다.
- 소리는 나오지 않습니다.
- 각 단계는 아래 "기능"에서 GIF로 나눠 자세히 설명합니다.

https://github.com/user-attachments/assets/73ef8403-c1af-4711-bfcf-a988a6a845de

## 핵심 결과

| 측정한 것 | 결과 | 의미 |
|---|---|---|
| 품질: 멈춰 있을 때 고개 떨림 | **37% 감소** | 초당 3.22도에서 2.03도로 줄어듦 |
| 품질: 입력이 끊긴 뒤 복귀 | **1.1초** | 끊김 판단(1초) 직후 기본 자세로 돌아가기 시작 |
| 원격: 호스트와 원격 화면의 차이 | **약 0.10초** | 원격 화면이 약 0.1초 늦게 따라감 |
| 원격: 입력 10%를 잃었을 때 | **1.01배** | 고개 움직임이 손실 없을 때와 거의 같음 |
| 원격: 전송량 | **약&nbsp;1.1KB/s** | 표정·고개·눈을 모두 보내는 초당 데이터 양 |

- 같은 표정 녹화를 다시 재생하면서 조건만 바꿔 측정했습니다.
- 원격 항목은 한 PC에서 호스트와 원격 프로그램을 함께 실행해 측정했습니다. 데이터는 Photon 클라우드를 거쳤습니다.

## 기능

### 01 입력

#### iPhone 얼굴 추적: 표정 52개와 고개·눈을 그대로 반영

iPhone 앱(iFacialMocap)이 보내는 표정 값과 고개·눈 회전을 받아 아바타에 바로 적용합니다. 아바타의 고개와 눈은 사용자가 움직인 쪽과 같은 방향으로 움직입니다.

![iPhone 화면과 아바타가 같은 방향으로 고개를 돌림](Media/Readme/01-iphone-input.gif)

### 02 품질

#### 떨림 필터: 멈춰 있을 때 떨림 37% 감소

가만히 있어도 받은 값이 조금씩 흔들려 아바타가 떨립니다. 움직임 속도에 따라 거르는 정도를 바꾸는 One Euro 필터를 써서, 느린 움직임의 흔들림은 줄이고 빠른 움직임은 늦지 않게 따라가도록 했습니다.

![필터를 끈 화면과 켠 화면을 같은 녹화로 비교](Media/Readme/02-filter.gif)

#### 끊김 복귀: 입력이 끊겨도 1.1초 뒤 자연스럽게 정면으로

iPhone 연결이 끊기면 아바타가 마지막 자세로 굳지 않고, 기본 자세로 천천히 돌아갑니다. 다시 연결되면 iPhone 움직임을 부드럽게 다시 따라갑니다.

![입력이 끊긴 뒤 고개가 정면으로 천천히 돌아옴](Media/Readme/03-dropout.gif)

### 03 원격

#### 화면 동기화: 원격 화면이 약 0.10초 차이로 같은 움직임

호스트 PC가 보정과 필터까지 마친 값을 보내고, 원격 PC는 받은 값을 같은 필터로 부드럽게 적용합니다. 계산을 호스트 한 곳에서만 하므로 화면마다 결과가 달라지지 않습니다.

![호스트 화면과 원격 화면이 함께 고개를 돌림](Media/Readme/04-remote-sync.gif)

#### 손실 내성: 입력 10%를 잃어도 움직임이 끊기지 않음

입력의 10%를 일부러 버린 상태로 같은 녹화를 재생했습니다. 원격 화면의 고개 움직임 그래프가 손실이 없을 때와 거의 겹칩니다.

![손실 0%와 10% 화면, 두 그래프가 겹침](Media/Readme/05-packet-loss.gif)

#### 카메라 전환: 호스트가 바꾸면 모든 화면이 함께 전환

카메라 번호는 호스트가 관리합니다. 호스트에서 카메라를 바꾸면 원격 화면도 같은 카메라로 바뀌고, 나중에 접속한 화면도 현재 카메라로 시작합니다.

![원격 화면의 카메라가 바뀜](Media/Readme/06-camera-switch.gif)

### 04 방송

#### 소품 반응: 던진 음식과 쓰다듬기에 아바타가 반응

음식 소품에 맞으면 고개가 밀렸다 돌아오고, 쓰다듬으면 웃습니다. 원격 화면에도 같은 소품이 같은 순서로 날아와 같은 자리에 맞습니다.

![호스트와 원격 화면에 같은 소품이 날아와 맞음](Media/Readme/07-props.gif)

#### OBS 합성: 배경 없이 아바타만 방송 화면에 겹침

같은 PC의 다른 프로그램으로 화면을 넘기는 Spout2로 투명 배경의 아바타만 보내, OBS 방송 화면 위에 바로 겹칠 수 있습니다.

![투명 배경 아바타가 OBS 화면에 합성됨](Media/Readme/08-transparent-obs.gif)

#### Warudo 연동: 다른 방송 앱의 아바타도 함께 움직임

아바타 움직임을 프로그램끼리 주고받는 규격인 VMC 프로토콜로 표정과 고개 회전을 보내, Warudo 같은 다른 방송 앱에서도 같은 움직임을 쓸 수 있습니다.

![Warudo 아바타가 같은 방향으로 움직임](Media/Readme/09-warudo-vmc.gif)

## 구조

```mermaid
flowchart LR
    accTitle: 호스트 처리와 원격 동기화 구조
    accDescr: 호스트 PC가 iPhone 입력을 해석하고 보정한 뒤 One Euro 필터를 거쳐 아바타에 적용한다. 필터를 마친 값은 70바이트 프레임으로 Photon Fusion 2를 거쳐 원격 PC로 가고, 적용된 아바타는 Spout2와 VMC로 방송 앱에 전달된다.

    iphone_input["iPhone<br/>iFacialMocap"]

    subgraph host_pc ["호스트 PC"]
        parse_calibrate["해석·머리 보정"] --> one_euro_filter["One Euro 필터"]
        one_euro_filter --> avatar_apply["아바타 적용<br/>표정·머리·눈"]
        one_euro_filter --> frame_encode["70바이트 프레임"]
    end

    subgraph remote_pc ["원격 PC"]
        frame_decode["프레임 복원"] --> remote_apply["같은 필터로 적용"]
    end

    subgraph broadcast_apps ["방송 앱"]
        obs_studio["OBS"]
        warudo_app["Warudo"]
    end

    iphone_input -->|"UDP"| parse_calibrate
    frame_encode -->|"Photon Fusion 2"| frame_decode
    avatar_apply -->|"Spout2"| obs_studio
    avatar_apply -->|"VMC"| warudo_app

    classDef primary fill:#dbeafe,stroke:#2563eb,stroke-width:2px,color:#1e3a5f
    classDef success fill:#dcfce7,stroke:#16a34a,stroke-width:2px,color:#14532d

    class parse_calibrate,one_euro_filter primary
    class avatar_apply,remote_apply success
```

- 보정과 필터는 호스트 PC에서만 계산합니다. 원격 PC는 계산이 끝난 값을 받아 적용만 하므로, 어느 화면에서 봐도 같은 결과가 나옵니다.
- 원격 PC는 받은 값을 호스트와 같은 필터로 적용해, 네트워크로 값이 늦거나 빠져도 움직임이 튀지 않게 합니다.
- 한 프레임은 70바이트입니다. 표정 52개는 1바이트씩, 머리·눈 각도는 2바이트씩 압축해 실수 그대로 보낼 때(244바이트)보다 약 71% 작습니다.

## 문제 해결

| 문제 | 원인 | 해결 |
|---|---|---|
| VRM 모델에서 받은 표정이 사라짐 | VRM 라이브러리(UniVRM)가 매 프레임 끝에 표정을 다시 덮어씀 | 표정을 VRM 라이브러리보다 나중에 적용하도록 실행 순서를 옮김 |
| 고개 좌우만 거울처럼 반대로 움직임 | iPhone의 좌우 회전 방향이 다른 축과 반대 | 고개 동작 5가지를 녹화해 회전 축마다 비교하고, 좌우 방향만 뒤집음 |
| 입력이 끊기면 자세가 순간적으로 튐 | 끊김을 감지하고 0.13초 만에 기본 자세로 바꿈 | 머리는 1초, 표정은 0.5초에 걸쳐 서서히 섞음 |

## 한계

- 원격 측정은 한 PC에서만 했습니다. 서로 다른 PC 사이의 지연은 아직 측정하지 않았습니다.
- 호스트 PC가 나가면 원격 세션도 끝납니다.
- Spout2 송출은 Windows에서만 동작합니다.

## 실행 방법

1. Unity 2022.3.62f3으로 프로젝트를 열고 `Assets/Scenes/main.unity`를 엽니다.
2. 아래 "시연 모델·소품"에서 아바타 모델을 받아 씬에 넣습니다.
3. `iFacialMocapAnimator`의 `Packet Source`에 `UDPReceiver`(iPhone 실시간) 또는 `FacialMocapPacketReplayer`(녹화 재생)를 연결하고 Play를 누릅니다.

원격 동기화에는 Photon Fusion 2 SDK와 App ID가 필요합니다. SDK가 없어도 나머지 기능은 그대로 동작합니다.

## 시연 모델·소품

모델 파일은 저장소에 포함하지 않습니다.

| 자산 | 제작 | 배포처 |
|---|---|---|
| ぞん子 type-N 퍼펙트싱크판 | ZONe | [BOOTH](https://booth.pm/ja/items/4469670) |
| Food Kit (던지기 소품, CC0) | Kenney | [kenney.nl](https://kenney.nl/assets/food-kit) |
