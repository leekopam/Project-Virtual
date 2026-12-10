import { AbsoluteFill, Img, interpolate, Series, staticFile, useCurrentFrame } from "remotion";

import { FPS, rowAt, sceneFrames } from "./timeline.mjs";

// 화면 배치 상수 - 1920x1080 기준. 소리 없음, 설명은 단계 이름표와 자막으로만 한다.
const FONT = "'Malgun Gothic', 'Apple SD Gothic Neo', sans-serif";
const COLORS = { bg: "#0f1220", panel: "rgba(15, 18, 32, 0.82)", accent: "#7E57C2", text: "#f4f5fb", sub: "#aeb3c7", ok: "#3ecf8e", off: "#ff7a7a" };
const FADE_FRAMES = 8;
const FRAME_WIDTH = 1280;
const FRAME_HEIGHT = 720;
const PAIR_TOP = 150;                 // 좌우 비교 화면의 위쪽 여백(단계 이름표 아래)
const RECOVERY_LIMIT_SECONDS = 1.2;   // PRD 끊김 복귀 기준
const LOSS_RATIO_LIMIT = 1.5;         // PRD 손실 내성 기준
const isPositive = (value) => typeof value === "number" && value > 0;
const MODEL_CREDIT = "모델: ぞん子 type-N Perfect Sync ©ZONe";
const session = (file) => staticFile(`session/${file}`);

export const DemoVideo = ({ scenes, values, metrics }) => (
  <AbsoluteFill style={{ background: COLORS.bg, fontFamily: FONT, color: COLORS.text, wordBreak: "keep-all" }}>
    <Series>
      {scenes.map((scene) => (
        <Series.Sequence key={scene.id} durationInFrames={sceneFrames(scene)}>
          <Fade>
            <Scene scene={scene} values={values} metrics={metrics} />
          </Fade>
        </Series.Sequence>
      ))}
    </Series>
  </AbsoluteFill>
);

const Fade = ({ children }) => {
  const frame = useCurrentFrame();
  const opacity = interpolate(frame, [0, FADE_FRAMES], [0, 1], { extrapolateRight: "clamp" });
  return <AbsoluteFill style={{ opacity }}>{children}</AbsoluteFill>;
};

const Scene = ({ scene, values, metrics }) => {
  const avatar = metrics.avatar ?? {};
  const network = metrics.network ?? {};
  switch (scene.id) {
    case "title": return <TitleCard />;
    case "flow": return <Single scene={scene} values={values} caption={["iPhone(iFacialMocap) 표정·머리 -> UDP -> Unity 아바타", "실기기 녹화를 같은 적용 경로로 재생한 화면"]} />;
    case "filter": return <Pair scene={scene} values={values} labels={[["필터 끔", COLORS.off], ["One Euro 필터 켬", COLORS.ok]]}
      caption={filterCaption(avatar)} />;
    case "dropout": return <Single scene={scene} values={values} showReceiving caption={dropoutCaption(avatar.dropout)} />;
    case "network": return <Pair scene={scene} values={values} labels={[["퍼포머(호스트)", COLORS.accent], ["시청 클라이언트", COLORS.accent]]}
      caption={networkCaption(network.net_loss0_client, network.net_loss0_host, metrics.latency)} />;
    case "loss": return <Pair scene={scene} values={values} labels={[["손실 0%", COLORS.ok], ["입력 손실 10%", COLORS.off]]}
      caption={lossCaption(network.net_loss0_client, network.net_loss10_client)} />;
    case "camera": return <Single scene={scene} values={values} caption={["시청자가 1·2·3 키로 카메라 전환 요청 -> 호스트가 정해 모든 화면에 같은 번호", "6초마다 다음 카메라 요청(자동 시연)"]} />;
    case "architecture": return <ArchitectureCard />;
    default: return <EndCard />;
  }
};

// 실행본 하나의 캡처 프레임을 영상 시각에 맞춰 보여 준다.
const CaptureFrame = ({ source, values, width, height, showReceiving }) => {
  const frame = useCurrentFrame();
  const row = rowAt(values[source.run] ?? [], source.start + frame / FPS);
  if (!row) return <Missing run={source.run} width={width} height={height} />;
  return (
    <div style={{ position: "relative", width, height, overflow: "hidden" }}>
      <Img src={session(`${source.run}/${String(row.frame).padStart(5, "0")}.jpg`)} style={{ width, height }} />
      {showReceiving && <ReceivingBadge receiving={row.receiving === 1} />}
    </div>
  );
};

const Missing = ({ run, width, height }) => (
  <div style={{ width, height, display: "flex", alignItems: "center", justifyContent: "center", background: "#1b2034", color: COLORS.sub, fontSize: 28 }}>
    캡처 없음: {run}
  </div>
);

const ReceivingBadge = ({ receiving }) => (
  <div style={{ position: "absolute", right: 40, top: 40, padding: "10px 22px", borderRadius: 10, fontSize: 30, fontWeight: 700,
    background: COLORS.panel, border: `3px solid ${receiving ? COLORS.ok : COLORS.off}` }}>
    {receiving ? "입력 수신 중" : "입력 끊김 -> 기본 표정"}
  </div>
);

const Single = ({ scene, values, caption, showReceiving = false }) => (
  <AbsoluteFill>
    <CaptureFrame source={scene.sources[0]} values={values} width={1920} height={1080} showReceiving={showReceiving} />
    <PartLabel text={scene.part} />
    <Caption lines={caption} />
  </AbsoluteFill>
);

// 좌우 비교: 실행본 두 개를 같은 시각으로 나란히 둔다.
const Pair = ({ scene, values, labels, caption }) => {
  const sources = scene.reverse ? [...scene.sources].reverse() : scene.sources;
  const width = 960;
  const height = Math.round((width * FRAME_HEIGHT) / FRAME_WIDTH);
  return (
    <AbsoluteFill>
      {sources.map((source, i) => (
        <div key={source.run} style={{ position: "absolute", left: i * width, top: PAIR_TOP }}>
          <CaptureFrame source={source} values={values} width={width} height={height} />
          <div style={{ position: "absolute", top: 24, left: 0, right: 0, textAlign: "center" }}>
            <span style={{ background: COLORS.panel, border: `3px solid ${labels[i][1]}`, borderRadius: 12, padding: "8px 24px", fontSize: 32, fontWeight: 700 }}>{labels[i][0]}</span>
          </div>
        </div>
      ))}
      <div style={{ position: "absolute", left: width - 2, top: PAIR_TOP, width: 4, height, background: COLORS.bg }} />
      <PartLabel text={scene.part} />
      <Caption lines={caption} />
    </AbsoluteFill>
  );
};

const PartLabel = ({ text }) => (
  <div style={{ position: "absolute", left: 60, top: 48, padding: "10px 22px", borderRadius: 10, background: COLORS.accent, fontSize: 30, fontWeight: 700 }}>
    {text}
  </div>
);

// 자막은 2줄 이하.
const Caption = ({ lines }) => (
  <div style={{ position: "absolute", left: 0, right: 0, bottom: 56, display: "flex", justifyContent: "center" }}>
    <div style={{ background: COLORS.panel, padding: "18px 36px", borderRadius: 14, textAlign: "center", maxWidth: 1600 }}>
      {[].concat(lines).slice(0, 2).map((line, i) => (
        <div key={i} style={{ fontSize: i === 0 ? 42 : 30, fontWeight: i === 0 ? 700 : 400, color: i === 0 ? COLORS.text : COLORS.sub, lineHeight: 1.4 }}>{line}</div>
      ))}
    </div>
  </div>
);

// 자막 수치는 run_captures.py가 남긴 metrics.json에서만 가져온다(값이 없으면 수치 없이 설명만).
const filterCaption = (avatar) => {
  const off = avatar.filter_off;
  const on = avatar.filter_on;
  if (!isPositive(off?.still_median) || typeof on?.still_median !== "number") return ["같은 녹화를 필터 끔/켬으로 재생"];
  const reduction = Math.round(((off.still_median - on.still_median) / off.still_median) * 100);
  return ["같은 녹화, 필터만 끔/켬", `정면 정지 구간 머리 떨림(각속도 중앙값) ${off.still_median} -> ${on.still_median}도/초 (${reduction}% 감소)`];
};

const dropoutCaption = (dropout) => {
  if (typeof dropout?.delay_s !== "number") return ["입력이 끊기면 마지막 자세 유지 뒤 기본 표정으로 복귀"];
  return ["입력이 끊기면 1초 판정 뒤 기본 표정 + 자동 깜빡임·호흡", `마지막 패킷 뒤 ${dropout.delay_s}초에 복귀 시작 (기준 ${RECOVERY_LIMIT_SECONDS}초 이내)`];
};

const networkCaption = (client, host, latency) => {
  if (!client || !host) return ["Photon Fusion으로 표정 70바이트 프레임 동기화"];
  const display = isPositive(latency?.display_median_ms) ? ` · 노트북 표시 지연 약 ${latency.display_median_ms}ms(참고)` : "";
  return ["Photon Fusion으로 표정 70바이트 프레임 동기화", `왕복 지연(RTT) ${rttText(client)} · 호스트 송신 ${host.sent_kbps}KB/s${display}`];
};

const rttText = ({ rtt_min: low, rtt_max: high }) => (low === high ? `${low}ms` : `${low}~${high}ms`);

const lossCaption = (zero, ten) => {
  if (!isPositive(zero?.head_speed_p95) || !isPositive(ten?.head_speed_p95)) return ["호스트 입력에서 패킷 10%를 버려도 원격 화면이 끊기지 않음"];
  return ["호스트 입력에서 패킷 10%를 버려도 원격 화면이 끊기지 않음",
    `원격 화면 머리 각속도 p95 ${zero.head_speed_p95} -> ${ten.head_speed_p95}도/초 (${(ten.head_speed_p95 / zero.head_speed_p95).toFixed(2)}배, 기준 ${LOSS_RATIO_LIMIT}배 이하)`];
};

const TitleCard = () => (
  <AbsoluteFill style={{ justifyContent: "center", alignItems: "center" }}>
    <div style={{ fontSize: 104, fontWeight: 700 }}>Project-Virtual</div>
    <div style={{ fontSize: 42, color: COLORS.sub, marginTop: 28 }}>iPhone 얼굴 추적을 Unity 아바타와 원격 시청 화면까지 잇는 1인 버추얼 방송 도구</div>
  </AbsoluteFill>
);

const ARCHITECTURE = [
  ["iPhone", "iFacialMocap 52개 표정 + 머리·눈"],
  ["수신", "UDP 검증 · 녹화/재생 · 끊김 판정"],
  ["적용", "One Euro 필터 · 캘리브레이션 · VRM 1.0"],
  ["동기화", "Photon Fusion 호스트 · 70바이트 양자화"],
  ["시청", "원격 아바타 · 카메라 3대 전환"],
];

const ArchitectureCard = () => (
  <AbsoluteFill style={{ justifyContent: "center", alignItems: "center" }}>
    <PartLabel text="구조" />
    <div style={{ display: "flex", alignItems: "center", gap: 18 }}>
      {ARCHITECTURE.map(([title, detail], i) => (
        <div key={title} style={{ display: "flex", alignItems: "center", gap: 18 }}>
          <div style={{ width: 300, padding: "28px 20px", borderRadius: 16, border: `3px solid ${COLORS.accent}`, textAlign: "center" }}>
            <div style={{ fontSize: 40, fontWeight: 700 }}>{title}</div>
            <div style={{ fontSize: 24, color: COLORS.sub, marginTop: 12, lineHeight: 1.4 }}>{detail}</div>
          </div>
          {i < ARCHITECTURE.length - 1 && <div style={{ fontSize: 44, color: COLORS.sub }}>-&gt;</div>}
        </div>
      ))}
    </div>
    <div style={{ position: "absolute", bottom: 90, fontSize: 30, color: COLORS.sub }}>VMC 송신으로 다른 방송 앱(Warudo 등)에도 값을 보낼 수 있음</div>
  </AbsoluteFill>
);

const EndCard = () => (
  <AbsoluteFill style={{ justifyContent: "center", alignItems: "center" }}>
    <div style={{ fontSize: 88, fontWeight: 700 }}>Project-Virtual</div>
    <div style={{ fontSize: 36, color: COLORS.sub, marginTop: 24 }}>Unity 2022.3 · UniVRM 1.0 · Photon Fusion 2</div>
    <div style={{ position: "absolute", bottom: 60, fontSize: 24, color: COLORS.sub }}>{MODEL_CREDIT}</div>
  </AbsoluteFill>
);
