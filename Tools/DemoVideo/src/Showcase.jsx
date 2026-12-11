import { AbsoluteFill, Img, interpolate, OffthreadVideo, Series, spring, staticFile, useCurrentFrame, useVideoConfig } from "remotion";

import { C, Canvas, ChapterTag, GAP, H, Legend, LineChart, NUMERIC, Panel, Pill, ProofBadge, SAFE_X, SAFE_Y, TYPE, W, frameFile } from "./design.jsx";
import { jitterSummary, FILTER_PLAY, FILTER_REPLAY, DROPOUT_START, HOOK_PHONE_OFFSET, HOOK_START, REMOTE_PLAY, REMOTE_REPLAY_SPAN, replayRate, SHOWCASE_SCENES, showcaseFrames } from "./showcaseScenes.mjs";
import { FPS, rowAt } from "./timeline.mjs";

// 시연 영상 1차본. 원칙: 캐릭터는 가리지 않고(정보는 화면 밖 띠·레일), 실제 녹화엔 재생 방식·배속을 화면 안에 표기,
// 수치는 캡처 기록(values.csv·metrics.json)과 작업계획서 실측값만 쓴다.

const MODEL_CREDIT = "모델: ぞん子 type-N Perfect Sync ©ZONe";
const evidence = (file) => staticFile(`session/evidence/${file}`);
const SCENE_FADE = 8;
const TOP = SAFE_Y + 76;                       // 장 태그 아래 화면 시작
const HALF_W = (W - SAFE_X * 2 - GAP) / 2;     // 좌우 비교 패널 너비
const PAIR_H = 640;                             // 좌우 비교 패널 높이(16:9보다 높여 화면 아래가 비지 않게 양옆을 자른다)
const WIDE_W = 1440;                            // 한 화면만 크게 보여 주는 장면(카메라)
const WIDE_H = 810;
const WIDE_X = (W - WIDE_W) / 2;

export const Showcase = ({ values, metrics, plan }) => (
  <Canvas>
    <Series>
      {SHOWCASE_SCENES.map((scene) => (
        <Series.Sequence key={scene.id} durationInFrames={showcaseFrames(scene)}>
          <SceneFade frames={showcaseFrames(scene)}>
            <Scene id={scene.id} seconds={scene.seconds} values={values} metrics={metrics} plan={plan} />
          </SceneFade>
        </Series.Sequence>
      ))}
    </Series>
  </Canvas>
);

// 장면 시작·끝에서 짧게 어둡게 이어 준다.
const SceneFade = ({ frames, children }) => {
  const frame = useCurrentFrame();
  const opacity = interpolate(frame, [0, SCENE_FADE, frames - SCENE_FADE, frames], [0, 1, 1, 0], { extrapolateLeft: "clamp", extrapolateRight: "clamp" });
  return <AbsoluteFill style={{ opacity }}>{children}</AbsoluteFill>;
};

// 글자·카드 등장: 살짝 올라오며 나타난다.
const Enter = ({ delay = 0, children, style }) => {
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();
  const p = spring({ frame: frame - delay, fps, config: { damping: 200 } });
  return <div style={{ opacity: p, transform: `translateY(${(1 - p) * 24}px)`, ...style }}>{children}</div>;
};

const useSeconds = () => useCurrentFrame() / FPS;

// 실행본 캡처를 영상 시각에 맞춰 재생하는 패널.
const CapturePanel = ({ run, values, start, rate = 1, ...panel }) => {
  const t = start + useSeconds() * rate;
  const row = rowAt(values[run] ?? [], t);
  return <Panel src={row ? frameFile(run, row.frame) : null} {...panel} />;
};

const rowNow = (values, run, t) => rowAt(values[run] ?? [], t);

const Scene = ({ id, seconds, values, metrics, plan }) => {
  switch (id) {
    case "hook": return <Hook values={values} />;
    case "iphone": return <IPhone values={values} start={plan.iphone} />;
    case "filter": return <Filter values={values} seconds={seconds} jitter={jitterSummary(metrics)} />;
    case "dropout": return <Dropout values={values} metrics={metrics} />;
    case "remote": return <Remote values={values} plan={plan} seconds={seconds} />;
    case "loss": return <Loss values={values} start={plan.loss} startTen={plan.lossTen} seconds={seconds} />;
    case "camera": return <Camera values={values} start={plan.camera} />;
    case "props": return <Props values={values} start={plan.props} startHost={plan.propsHost} seconds={seconds} />;
    case "alpha": return <Alpha values={values} />;
    case "warudo": return <Warudo start={plan.warudo} />;
    case "architecture": return <Architecture />;
    default: return <End metrics={metrics} plan={plan} />;
  }
};

// 공통: 화면 아래 정보 띠(판정 + 설명 한 줄).
const Band = ({ x, y, w, title, color = C.text, children }) => (
  <div style={{ position: "absolute", left: x, top: y, width: w }}>
    <Enter delay={10}>
      <div style={{ fontSize: TYPE.label, fontWeight: 700, color }}>{title}</div>
      {children ? <div style={{ fontSize: TYPE.small, color: C.sub, marginTop: 10, lineHeight: 1.5, ...NUMERIC }}>{children}</div> : null}
    </Enter>
  </div>
);

const Stat = ({ value, label, color = C.text }) => (
  <div>
    <div style={{ fontSize: 64, fontWeight: 800, color, lineHeight: 1.05, ...NUMERIC }}>{value}</div>
    <div style={{ fontSize: TYPE.small, color: C.sub }}>{label}</div>
  </div>
);

// ---- 도입 ----
// 왼쪽은 iPhone 화면 녹화에서 얼굴 부분만 잘라 960x1080으로 바꾼 영상(face.mp4)이다.
// 앱 얼굴은 거울처럼 그려져 아바타와 회전 방향이 반대로 보이므로 좌우를 뒤집어 같은 방향으로 맞추고, 라벨에 반전을 밝힌다.
const HOOK_PHONE_VIDEO = staticFile("session/iphone_screen/face.mp4");
const Hook = ({ values }) => {
  const half = W / 2;
  const t = HOOK_START + useSeconds();
  const row = rowNow(values, "hook_live", t);
  return (
    <>
      <OffthreadVideo src={HOOK_PHONE_VIDEO} startFrom={Math.round((HOOK_START + HOOK_PHONE_OFFSET) * FPS)} muted
        style={{ position: "absolute", left: 0, top: 0, width: half, height: H, transform: "scaleX(-1)" }} />
      {row ? <Img src={frameFile("hook_live", row.frame)} style={{ position: "absolute", left: half, top: 0, width: half, height: H, objectFit: "cover" }} /> : null}
      <div style={{ position: "absolute", left: half - 2, top: 0, width: 4, height: H, background: C.accent }} />
      <div style={{ position: "absolute", left: 0, bottom: 0, width: half, height: 420, background: "linear-gradient(transparent, rgba(11,13,18,0.92))" }} />
      <ProofBadge seconds={t} mode="iPhone 실시간 입력" style={{ right: SAFE_X, top: SAFE_Y }} />
      <div style={{ position: "absolute", left: SAFE_X, top: SAFE_Y }}><Pill>iPhone 화면 · 좌우 반전</Pill></div>
      <div style={{ position: "absolute", left: half + 40, top: SAFE_Y + 70 }}><Pill active>PC · Unity 아바타</Pill></div>
      <div style={{ position: "absolute", right: half + 40, top: SAFE_Y, textAlign: "right" }}>
        <div style={{ fontSize: TYPE.small, color: C.sub }}>아바타 고개 각도</div>
        <div style={{ fontSize: 88, fontWeight: 700, ...NUMERIC }}>{row ? row.yaw.toFixed(1) : "-"}°</div>
      </div>
      <div style={{ position: "absolute", left: SAFE_X, bottom: SAFE_Y + 40 }}>
        <Enter delay={6}><div style={{ fontSize: TYPE.label, fontWeight: 700, color: C.accent, marginBottom: 12 }}>Project Virtual</div></Enter>
        <Enter delay={16}><div style={{ fontSize: TYPE.headline, fontWeight: 700, lineHeight: 1.25 }}>내 얼굴 그대로 움직이는</div></Enter>
        <Enter delay={26}><div style={{ fontSize: TYPE.headline, fontWeight: 700, lineHeight: 1.25 }}>방송용 아바타</div></Enter>
      </div>
    </>
  );
};

// ---- 01 입력: iPhone ----
const IPhone = ({ values, start }) => {
  const t = start + useSeconds();
  const row = rowNow(values, "avatar_filter_on", t);
  const panelW = 1280;
  const panelH = 720;
  const railX = SAFE_X + panelW + 48;
  const meters = row ? [["머리 좌우", row.yaw, 60], ["머리 상하", row.pitch, 30], ["머리 기울기", row.roll, 30], ["입 벌림", row.jaw, 100]] : [];
  return (
    <>
      <ChapterTag number="01" name="입력 · iPhone 얼굴 추적" />
      <ProofBadge seconds={t} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <CapturePanel run="avatar_filter_on" values={values} start={start} x={SAFE_X} y={TOP} w={panelW} h={panelH} label="Unity 아바타" active />
      <div style={{ position: "absolute", left: railX, top: TOP, width: W - SAFE_X - railX }}>
        <Enter><div style={{ fontSize: TYPE.small, color: C.sub, marginBottom: 24 }}>iPhone이 보낸 값</div></Enter>
        {meters.map(([name, v, range], i) => (
          <Enter key={name} delay={6 + i * 4} style={{ marginBottom: 34 }}>
            <div style={{ display: "flex", justifyContent: "space-between", fontSize: TYPE.small }}>
              <span>{name}</span><span style={{ fontWeight: 700, ...NUMERIC }}>{v.toFixed(1)}{name === "입 벌림" ? "" : "°"}</span>
            </div>
            <Meter value={v} range={range} centered={name !== "입 벌림"} />
          </Enter>
        ))}
      </div>
      <Band x={SAFE_X} y={TOP + panelH + 36} w={panelW} title="고개 방향과 입 모양을 그대로 전달" />
    </>
  );
};

// 값 막대: 가운데 0 기준(회전) 또는 왼쪽 0 기준(입 벌림).
const Meter = ({ value, range, centered }) => {
  const width = 380;
  const ratio = Math.max(-1, Math.min(1, value / range));
  const left = centered ? width / 2 + Math.min(0, ratio) * (width / 2) : 0;
  const barW = centered ? Math.abs(ratio) * (width / 2) : Math.max(0, ratio) * width;
  return (
    <div style={{ position: "relative", width, height: 12, borderRadius: 6, background: C.surface, marginTop: 10 }}>
      {centered ? <div style={{ position: "absolute", left: width / 2 - 1, top: -4, width: 2, height: 20, background: C.muted }} /> : null}
      <div style={{ position: "absolute", left, top: 0, width: barW, height: 12, borderRadius: 6, background: C.accent }} />
    </div>
  );
};

// ---- 02 품질: 떨림 필터 ----
const DOT_SPAN = 0.55;
const TRACK_RANGE = [-10, 48];
const DirectionDots = ({ rows, color, until, x, y, w }) => {
  const inside = rows.filter((r) => r.receiving !== 0 && r.time >= until - DOT_SPAN && r.time <= until);
  const px = (yaw) => ((Math.max(TRACK_RANGE[0], Math.min(TRACK_RANGE[1], yaw)) - TRACK_RANGE[0]) / (TRACK_RANGE[1] - TRACK_RANGE[0])) * w;
  return (
    <svg style={{ position: "absolute", left: x, top: y, overflow: "visible" }} width={w} height={40}>
      <line x1={0} x2={w} y1={20} y2={20} stroke={C.line} strokeWidth={2} />
      {inside.map((r, i) => {
        const isLatest = i === inside.length - 1;
        return <circle key={i} cx={px(r.yaw)} cy={20} r={isLatest ? 13 : 8} fill={color} opacity={0.35 + (0.65 * i) / Math.max(1, inside.length - 1)}
          stroke={isLatest ? C.text : "none"} strokeWidth={3} />;
      })}
    </svg>
  );
};

const Filter = ({ values, seconds, jitter }) => {
  const s = useSeconds();
  const isReplay = s >= FILTER_PLAY.seconds;
  const rate = isReplay ? replayRate(seconds) : 1;
  const t = isReplay ? FILTER_REPLAY.start + (s - FILTER_PLAY.seconds) * rate : FILTER_PLAY.start + s;
  const panelH = 640;
  const bandY = TOP + panelH + 36;
  const sides = [
    { run: "avatar_filter_off", label: "필터 끔", tone: C.warn, verdict: "덜컹거림", detail: "점 간격이 들쭉날쭉", color: C.warn },
    { run: "avatar_filter_on", label: "필터 켬", active: true, verdict: "부드러움", detail: jitter ? `점 간격이 고름 · 떨림 ${Math.abs(jitter.percent)}% 감소` : "점 간격이 고름", color: C.accent },
  ];
  return (
    <>
      <ChapterTag number="02" name="품질 · 떨림 필터" />
      <ProofBadge seconds={t} speed={isReplay ? `${rate.toFixed(2)}배속 다시 보기` : "1.0배속"} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      {sides.map((side, i) => {
        const x = SAFE_X + i * (HALF_W + GAP);
        const row = rowNow(values, side.run, t);
        return (
          <div key={side.run}>
            <Panel src={row ? frameFile(side.run, row.frame) : null} label={side.label} tone={side.tone} active={side.active} x={x} y={TOP} w={HALF_W} h={panelH} />
            <div style={{ position: "absolute", left: x + 8, top: bandY, width: HALF_W - 16, display: "flex", justifyContent: "space-between", alignItems: "baseline" }}>
              <span style={{ fontSize: TYPE.label, fontWeight: 700, color: side.color }}>{side.verdict}</span>
              {i === 0 ? <span style={{ fontSize: TYPE.small, color: C.sub }}>점 하나 = 한 프레임의 고개 방향</span> : null}
            </div>
            <DirectionDots rows={values[side.run] ?? []} color={side.color} until={t} x={x + 8} y={bandY + 66} w={HALF_W - 16} />
            <div style={{ position: "absolute", left: x + 8, top: bandY + 136, fontSize: TYPE.small, color: C.sub, ...NUMERIC }}>{side.detail}</div>
          </div>
        );
      })}
    </>
  );
};

// ---- 02 품질: 끊김 복귀 ----
const Dropout = ({ values, metrics }) => {
  const t = DROPOUT_START + useSeconds();
  const row = rowNow(values, "avatar_dropout", t);
  const dropout = metrics.avatar?.dropout ?? {};
  // 판정은 마지막 패킷 시각 기준(수신 플래그는 복귀 시작 때에야 바뀌어 아래 막대와 어긋난다).
  const isReceiving = typeof dropout.last_packet_s === "number" ? t <= dropout.last_packet_s : row?.receiving === 1;
  const panelW = 1280;
  const panelH = 720;
  const railX = SAFE_X + panelW + 48;
  const lastPacket = dropout.last_packet_s;
  const recovery = dropout.recovery_start_s;
  return (
    <>
      <ChapterTag number="02" name="품질 · 입력이 끊겨도 자연스럽게" />
      <ProofBadge seconds={t} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <CapturePanel run="avatar_dropout" values={values} start={DROPOUT_START} x={SAFE_X} y={TOP} w={panelW} h={panelH}
        label={isReceiving ? "입력 수신 중" : "입력 끊김"} tone={isReceiving ? undefined : C.warn} active={isReceiving} />
      <div style={{ position: "absolute", left: railX, top: TOP, width: W - SAFE_X - railX, display: "flex", flexDirection: "column", gap: 40 }}>
        <Enter><Stat value={typeof dropout.delay_s === "number" ? `${dropout.delay_s}초` : "-"} label="끊긴 뒤 복귀 시작" color={C.accent} /></Enter>
        <Enter delay={8}><div style={{ fontSize: TYPE.small, color: C.sub }}>고개 좌우 각도</div></Enter>
      </div>
      <LineChart x={railX + 70} y={TOP + 250} w={W - SAFE_X - railX - 70} h={300} from={DROPOUT_START} to={DROPOUT_START + 7} until={t}
        min={-60} max={60} unit="°" ticks={[-50, 0, 50]} cursor={lastPacket}
        series={[{ rows: values.avatar_dropout ?? [], key: "yaw", color: C.accent, width: 5 }]} />
      <div style={{ position: "absolute", left: railX + 70, top: TOP + 580, fontSize: TYPE.small, color: C.sub }}>점선 = 입력 끊김</div>
      <Timeline x={SAFE_X} y={TOP + panelH + 50} w={panelW} from={DROPOUT_START} to={DROPOUT_START + 7} now={t} lastPacket={lastPacket} recovery={recovery} />
    </>
  );
};

// 수신 상태 시간 막대: 수신 구간(파랑) / 끊김 구간(주황), 지금 위치 표시.
const Timeline = ({ x, y, w, from, to, now, lastPacket, recovery }) => {
  const px = (s) => ((Math.max(from, Math.min(to, s)) - from) / (to - from)) * w;
  const hasMarks = typeof lastPacket === "number" && typeof recovery === "number";
  return (
    <div style={{ position: "absolute", left: x, top: y, width: w }}>
      <div style={{ position: "relative", height: 16, borderRadius: 8, background: C.surface }}>
        {hasMarks ? <div style={{ position: "absolute", left: 0, width: px(lastPacket), height: 16, borderRadius: 8, background: C.accent }} /> : null}
        {hasMarks ? <div style={{ position: "absolute", left: px(lastPacket), width: w - px(lastPacket), height: 16, borderRadius: 8, background: C.warn }} /> : null}
        <div style={{ position: "absolute", left: px(now) - 3, top: -10, width: 6, height: 36, borderRadius: 3, background: C.text }} />
      </div>
      {hasMarks ? (
        <div style={{ position: "relative", height: 40, fontSize: TYPE.small, color: C.sub, marginTop: 12 }}>
          <span style={{ position: "absolute", left: 0 }}>입력 수신</span>
          <span style={{ position: "absolute", left: px(lastPacket) + 12 }}>입력 끊김</span>
        </div>
      ) : null}
    </div>
  );
};

// ---- 03 원격: 동기화 ----
// 원격 PC만 단색 배경으로 실행해 두 화면이 서로 다른 실행본임을 보이고,
// 1배속 뒤 가장 빠른 회전 구간을 느리게 다시 틀어 원격이 조금 늦게 따라오는 모습을 보여 준다.
const Remote = ({ values, plan, seconds }) => {
  const s = useSeconds();
  const isReplay = s >= REMOTE_PLAY.seconds;
  const rate = REMOTE_REPLAY_SPAN / (seconds - REMOTE_PLAY.seconds);
  const t = isReplay ? plan.remoteReplay + (s - REMOTE_PLAY.seconds) * rate : plan.remote + s;
  const shift = plan.remoteHost - plan.remote;
  const panelH = 520;
  const chartY = TOP + panelH + 110;
  const from = isReplay ? plan.remoteReplay : plan.remote;
  const to = isReplay ? plan.remoteReplay + REMOTE_REPLAY_SPAN : plan.remote + REMOTE_PLAY.seconds;
  const host = rowNow(values, "net_loss0_host", t + shift);
  const client = rowNow(values, "net_loss0_client", t);
  return (
    <>
      <ChapterTag number="03" name="원격 · 다른 PC와 동기화" />
      <ProofBadge seconds={t} speed={isReplay ? `${rate.toFixed(1)}배속 다시 보기` : "1.0배속"} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <Panel src={host ? frameFile("net_loss0_host", host.frame) : null} x={SAFE_X} y={TOP} w={HALF_W} h={panelH} label="호스트 PC" />
      <Panel src={client ? frameFile("net_loss0_client", client.frame) : null} x={SAFE_X + HALF_W + GAP} y={TOP} w={HALF_W} h={panelH}
        label="원격 PC" active verdict={isReplay && plan.remoteLag !== null ? `약 ${plan.remoteLag.toFixed(2)}초 뒤 따라옴` : null} />
      <div style={{ position: "absolute", left: SAFE_X, top: chartY - 72, fontSize: TYPE.small, color: C.sub }}>
        {isReplay ? "같은 순간의 고개 좌우 각도 · 점선은 지금 보이는 순간" : "두 PC의 고개 좌우 각도 (같은 시각으로 맞춤)"}
      </div>
      <LineChart x={SAFE_X + 80} y={chartY} w={1080} h={190} from={from} to={to} until={isReplay ? to : t} cursor={isReplay ? t : undefined}
        min={-60} max={60} unit="°" ticks={[-50, 0, 50]}
        series={[
          { rows: values.net_loss0_host ?? [], key: "yaw", shift, color: C.muted, width: 8 },
          { rows: values.net_loss0_client ?? [], key: "yaw", color: C.accent, width: 4 },
        ]} />
      <Legend items={[[C.muted, "호스트 PC (먼저 움직임)"], [C.accent, "원격 PC"]]} style={{ left: SAFE_X + 80, top: chartY + 214 }} />
      <div style={{ position: "absolute", left: SAFE_X + 1260, top: chartY - 72, display: "flex", flexDirection: "column", gap: 26 }}>
        {plan.remoteLag !== null ? <Enter delay={10}><Stat value={`약 ${plan.remoteLag.toFixed(2)}초`} label="두 화면 사이 지연" color={C.accent} /></Enter> : null}
        <Enter delay={18}><Stat value="약 1 KB/s" label="움직임 전송량" /></Enter>
      </div>
    </>
  );
};

// ---- 03 원격: 손실 내성 ----
const LOSS_CHART = { w: 1480, h: 150 };
const Loss = ({ values, start, startTen, seconds }) => {
  const t = start + useSeconds();
  const panelH = 520;
  const chartY = TOP + panelH + 130;
  return (
    <>
      <ChapterTag number="03" name="원격 · 데이터가 빠져도 끊기지 않음" />
      <ProofBadge seconds={t} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <CapturePanel run="net_loss0_client" values={values} start={start} x={SAFE_X} y={TOP} w={HALF_W} h={panelH} label="입력 손실 0%" active />
      <CapturePanel run="net_loss10_client" values={values} start={startTen} x={SAFE_X + HALF_W + GAP} y={TOP} w={HALF_W} h={panelH} label="입력 손실 10%" tone={C.warn} />
      <Band x={SAFE_X} y={TOP + panelH + 28} w={W - SAFE_X * 2} title="입력 10%를 잃어도 두 선이 거의 겹침" />
      <LineChart x={SAFE_X + 80} y={chartY} w={LOSS_CHART.w} h={LOSS_CHART.h} from={start} to={start + seconds} until={t}
        min={-60} max={60} unit="°" ticks={[-50, 0, 50]}
        series={[
          { rows: values.net_loss0_client ?? [], key: "yaw", color: C.accent, width: 8 },
          { rows: values.net_loss10_client ?? [], key: "yaw", shift: startTen - start, color: C.warn, width: 4 },
        ]} />
      <Legend items={[[C.accent, "손실 0% 고개 좌우 각도"], [C.warn, "손실 10%"]]} style={{ left: SAFE_X + 80, top: chartY + LOSS_CHART.h + 20 }} />
    </>
  );
};

// ---- 03 원격: 카메라 전환 ----
// 설명 칸 없이 화면을 크게 두고, 아래 한 줄로 무엇이 일어나는지만 말한다.
const Camera = ({ values, start }) => (
  <>
    <ChapterTag number="03" name="원격 · 카메라 전환 동기화" />
    <ProofBadge seconds={start + useSeconds()} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
    <CapturePanel run="net_camera_client" values={values} start={start} x={WIDE_X} y={TOP} w={WIDE_W} h={WIDE_H} label="원격 PC 화면" active />
    <Band x={WIDE_X} y={TOP + WIDE_H + 28} w={WIDE_W} title="호스트 PC에서 카메라를 바꾸면 원격 화면도 같이 바뀜" />
  </>
);

// ---- 04 방송: 소품 ----
// 네트워크 확인 빌드의 자동 상호작용(-auto-interaction 3)으로 3초마다 던지기·쓰다듬기를 번갈아 실행한 캡처.
// 원격 화면 기준 사건 시각(초). 음식 4개가 1초 안에 연달아 맞아 1배속 뒤 던지기 순간을 느리게 다시 보여 준다.
const PROP_EVENTS = [[12.3, "음식 4개 던짐"], [15.3, "쓰다듬기"], [18.3, "음식 4개 던짐"]];
const PROPS_PLAY = 5;
const PROPS_REPLAY = { start: 12.5, span: 0.9 };
const EVENT_SHOW = 1.2;
const Props = ({ values, start, startHost, seconds }) => {
  const panelH = PAIR_H;
  const s = useSeconds();
  const isReplay = s >= PROPS_PLAY;
  const rate = PROPS_REPLAY.span / (seconds - PROPS_PLAY);
  const t = isReplay ? PROPS_REPLAY.start + (s - PROPS_PLAY) * rate : start + s;
  const hostT = t + startHost - start;
  const event = PROP_EVENTS.find(([at]) => t >= at && t < at + EVENT_SHOW);
  const host = rowNow(values, "net_props_host", hostT);
  const client = rowNow(values, "net_props_client", t);
  return (
    <>
      <ChapterTag number="04" name="방송 · 소품 던지기 반응" />
      <ProofBadge seconds={t} speed={isReplay ? `${rate.toFixed(2)}배속 다시 보기` : "1.0배속"} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <Panel src={host ? frameFile("net_props_host", host.frame) : null} x={SAFE_X} y={TOP} w={HALF_W} h={panelH} label="호스트 PC" verdict={event?.[1]} />
      <Panel src={client ? frameFile("net_props_client", client.frame) : null} x={SAFE_X + HALF_W + GAP} y={TOP} w={HALF_W} h={panelH} label="원격 PC" active verdict={event?.[1]} />
      <Band x={SAFE_X} y={TOP + panelH + 40} w={W - SAFE_X * 2} title="연달아 날아온 음식과 쓰다듬기에 아바타가 반응">
        원격 PC에도 같은 음식이 같은 순서로 날아옴
      </Band>
    </>
  );
};

// ---- 04 방송: 투명 배경 합성 ----
const OBS_VIDEO = staticFile("session/obs/obs_broadcast.mp4");
const OBS_START_SECONDS = 22.3;   // OBS 녹화에서 고개를 좌우로 돌리는 구간(녹화 약 29.5~37.5초)
// 왼쪽: 투명 모드 출력(-capture-alpha 1로 저장한 PNG, 알파 0 부분을 체크무늬로 표시), 오른쪽: 같은 녹화를 받은 OBS 녹화.
// 두 캡처는 따로 실행해 시작 시각이 다르므로, 화면 변화량을 맞춰 구한 차이로 같은 순간을 나란히 보여 준다.
// 투명 출력 캡처 시각 = OBS 영상 시각 + 이 값. OBS 로그 녹화 시작(7.21초 늦음)과 화면 변화량 상관(최대 0.969, 7.22초)이 일치.
const ALPHA_SYNC_SECONDS = 7.22;
const CHECKER = "repeating-conic-gradient(#c9ced6 0% 25%, #f2f4f7 0% 50%) 0 0 / 32px 32px";
const alphaFrame = (frame) => staticFile(`session/alpha_send/${String(frame).padStart(5, "0")}.png`);
const Alpha = ({ values }) => {
  const panelH = PAIR_H;
  const sendRow = rowNow(values, "alpha_send", OBS_START_SECONDS + useSeconds() + ALPHA_SYNC_SECONDS);
  return (
    <>
      <ChapterTag number="04" name="방송 · 투명 배경으로 OBS 합성" />
      <ProofBadge mode="OBS 녹화" speed="1.0배속" style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <Panel x={SAFE_X} y={TOP} w={HALF_W} h={panelH}>
        <div style={{ position: "absolute", inset: 0, background: CHECKER }} />
        {sendRow ? <Img src={alphaFrame(sendRow.frame)} style={{ position: "absolute", inset: 0, width: "100%", height: "100%", objectFit: "cover" }} /> : null}
        <div style={{ position: "absolute", left: 20, top: 20 }}><Pill>보내는 화면 · 배경 투명</Pill></div>
      </Panel>
      <Panel x={SAFE_X + HALF_W + GAP} y={TOP} w={HALF_W} h={panelH} active>
        <OffthreadVideo src={OBS_VIDEO} startFrom={OBS_START_SECONDS * FPS} muted style={{ width: "100%", height: "100%", objectFit: "cover" }} />
        <div style={{ position: "absolute", left: 20, top: 20 }}><Pill active>OBS 방송 화면</Pill></div>
      </Panel>
      <Band x={SAFE_X} y={TOP + panelH + 40} w={W - SAFE_X * 2} title="배경 없이 아바타만 보내 방송 배경 위에 합성" />
    </>
  );
};

// ---- 04 방송: Warudo ----
// OBS 창 캡처(Windows Graphics Capture)로 Warudo 창만 1280x720·30fps 녹화했다. 확대하지 않도록 같은 크기로 놓는다.
const WARUDO_VIDEO = staticFile("session/warudo_video/warudo.mp4");
const WARUDO_W = 1280;
const WARUDO_H = 720;
const WARUDO_X = (W - WARUDO_W) / 2;
const Warudo = ({ start }) => (
    <>
      <ChapterTag number="04" name="방송 · Warudo로 VMC 송신" />
      <ProofBadge mode="Warudo 화면 녹화" seconds={start + useSeconds()} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <Panel x={WARUDO_X} y={TOP} w={WARUDO_W} h={WARUDO_H} active>
        <OffthreadVideo src={WARUDO_VIDEO} startFrom={Math.round(start * FPS)} muted style={{ position: "absolute", inset: 0, width: "100%", height: "100%" }} />
        <div style={{ position: "absolute", left: 20, top: 20 }}><Pill active>Warudo 화면</Pill></div>
      </Panel>
      <Band x={WARUDO_X} y={TOP + WARUDO_H + 36} w={WARUDO_W} title="다른 방송 앱의 아바타도 같은 방향으로 움직임" />
    </>
);

// ---- 구조 ----
// 모든 상자는 같은 크기 상수를 쓰고(글자에 맞춰 늘어나지 않음) 흐름도 전체를 화면 가운데에 둔다.
// 큰 글씨는 하는 일, 작은 글씨는 쓰는 기술 이름.
const NODE_W = 360;
const NODE_H = 232;
const NODE_GAP_X = 80;   // 화살표가 들어가는 가로 간격
const NODE_GAP_Y = 24;
const FLOW = [
  ["얼굴 입력", ["iPhone 또는 웹캠", "한 번에 하나"]],
  ["값 다듬기", ["떨림 줄이기", "끊기면 기본 표정"]],
  ["아바타 적용", ["VRM 1.0", "표정·머리·눈"]],
];
const OUTPUTS = [
  ["원격 PC 동기화", ["Photon Fusion"]],
  ["OBS 투명 합성", ["Spout2"]],
  ["방송 앱 연동", ["VMC · Warudo"]],
];
const FLOW_X = (W - ((FLOW.length + 1) * NODE_W + FLOW.length * NODE_GAP_X)) / 2;
const OUT_H = OUTPUTS.length * NODE_H + (OUTPUTS.length - 1) * NODE_GAP_Y;
const OUT_Y = (H - OUT_H) / 2 + 30;   // 장 태그와 겹치지 않게 조금 내린다
const ROW_Y = OUT_Y + (OUT_H - NODE_H) / 2;
const nodeX = (i) => FLOW_X + i * (NODE_W + NODE_GAP_X);
const outY = (i) => OUT_Y + i * (NODE_H + NODE_GAP_Y);
const ARROW_PAD = 14;

const Architecture = () => {
  const midY = ROW_Y + NODE_H / 2;
  const outX = nodeX(FLOW.length);
  const arrows = [
    ...FLOW.slice(1).map((_, i) => [nodeX(i) + NODE_W + ARROW_PAD, midY, nodeX(i + 1) - ARROW_PAD, midY]),
    ...OUTPUTS.map((_, i) => [nodeX(FLOW.length - 1) + NODE_W + ARROW_PAD, midY, outX - ARROW_PAD, outY(i) + NODE_H / 2]),
  ];
  return (
    <>
      <ChapterTag number="05" name="구조 · 전체 흐름" />
      <Enter delay={20}>
        <svg style={{ position: "absolute", left: 0, top: 0 }} width={W} height={H}>
          <defs>
            <marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto">
              <path d="M0,0 L10,5 L0,10 z" fill={C.accent} />
            </marker>
          </defs>
          {arrows.map(([x1, y1, x2, y2]) => <line key={`${x2}-${y2}`} x1={x1} y1={y1} x2={x2} y2={y2} stroke={C.accent} strokeWidth={3} markerEnd="url(#arrow)" />)}
        </svg>
      </Enter>
      {FLOW.map(([title, details], i) => (
        <Enter key={title} delay={i * 8}><Node title={title} details={details} x={nodeX(i)} y={ROW_Y} /></Enter>
      ))}
      {OUTPUTS.map(([title, details], i) => (
        <Enter key={title} delay={28 + i * 6}><Node title={title} details={details} x={outX} y={outY(i)} active /></Enter>
      ))}
    </>
  );
};

const Node = ({ title, details, x, y, active }) => (
  <div data-fit style={{ position: "absolute", left: x, top: y, width: NODE_W, height: NODE_H, boxSizing: "border-box", padding: "0 28px",
    display: "flex", flexDirection: "column", justifyContent: "center", borderRadius: 20, background: C.surface,
    border: `2px solid ${active ? C.accent : C.line}` }}>
    <div style={{ fontSize: TYPE.label, fontWeight: 700, whiteSpace: "nowrap" }}>{title}</div>
    <div style={{ fontSize: TYPE.small, color: C.sub, marginTop: 10, lineHeight: 1.4 }}>
      {details.map((item) => <div key={item} style={{ whiteSpace: "nowrap" }}>{item}</div>)}
    </div>
  </div>
);

// ---- 마무리 ----
const End = ({ metrics, plan }) => {
  const delay = metrics.avatar?.dropout?.delay_s;
  const jitter = jitterSummary(metrics);
  const lag = plan.remoteLag !== null ? `약 ${plan.remoteLag.toFixed(2)}초` : "-";
  const stats = [[jitter ? `${Math.abs(jitter.percent)}%` : "-", "떨림 감소"], [lag, "원격 화면 지연"], [typeof delay === "number" ? `${delay}초` : "-", "끊김 뒤 복귀 시작"], ["약 1 KB/s", "움직임 전송량"]];
  return (
    <AbsoluteFill style={{ justifyContent: "center", alignItems: "center" }}>
      <Enter><div style={{ fontSize: 96, fontWeight: 800 }}>Project Virtual</div></Enter>
      <div style={{ display: "flex", gap: 80, marginTop: 56 }}>
        {stats.map(([value, label], i) => <Enter key={label} delay={8 + i * 5}><Stat value={value} label={label} color={i === 0 ? C.accent : C.text} /></Enter>)}
      </div>
      <Enter delay={30}><div style={{ fontSize: TYPE.small, color: C.sub, marginTop: 64 }}>Unity 2022.3 · UniVRM 1.0 · Photon Fusion 2 · MediaPipe</div></Enter>
      <div style={{ position: "absolute", bottom: SAFE_Y, fontSize: TYPE.small, color: C.sub }}>{MODEL_CREDIT}</div>
    </AbsoluteFill>
  );
};
