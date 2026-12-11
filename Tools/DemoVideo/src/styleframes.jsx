import { AbsoluteFill, Img, Still, registerRoot } from "remotion";

import { C, Canvas, ChapterTag, FONT, GAP, H, Legend, LineChart, NUMERIC, Panel, Pill, ProofBadge, SAFE_X, SAFE_Y, TYPE, W, clock, frameFile, loadRuns } from "./design.jsx";

// 시연 영상 디자인 방향을 정하기 위한 정지 화면 시안 3장. 기존 Demo 컴포지션과 분리해 둔다.
// 렌더: npx remotion still src/styleframes.jsx <Hook|Filter|Remote> out/style/<이름>.png

// 시안에 쓰는 캡처 프레임과 기록 구간(측정 기록에서 고른 실제 시각).
const HOOK = { run: "avatar_filter_on", frame: 207, time: 7.393, yaw: -52.4 };
// 고개를 돌리는 구간(10.75~12.0초 측정): 프레임 간 이동량 변화 평균 0.66° → 0.08°(같은 녹화, values.csv 기준).
const FILTER = { off: { run: "avatar_filter_off", frame: 317 }, on: { run: "avatar_filter_on", frame: 316 },
  before: 2.1, after: 0.97, movingBefore: 0.66, movingAfter: 0.08 };
const REMOTE = { client: { run: "net_loss0_client", frame: 1230, time: 41.496 }, host: { run: "net_loss0_host", frame: 1408 }, offset: 6.205 };

// ---- 시안 1: 도입(실제 얼굴 | 아바타 원테이크) ----

const HookFrame = () => {
  const half = W / 2;
  return (
    <Canvas>
      <div style={{ position: "absolute", left: 0, top: 0, width: half, height: H, background: C.surface,
        display: "flex", flexDirection: "column", alignItems: "center", justifyContent: "center", gap: 20 }}>
        <div style={{ width: 220, height: 280, borderRadius: 120, border: `3px dashed ${C.muted}` }} />
        <div style={{ fontSize: TYPE.label, color: C.sub }}>실제 얼굴 촬영 자리</div>
        <div style={{ fontSize: TYPE.small, color: C.sub }}>같은 시각, 같은 테이크</div>
      </div>
      <Img src={frameFile(HOOK.run, HOOK.frame)} style={{ position: "absolute", left: half, top: 0, width: half, height: H, objectFit: "cover" }} />
      <div style={{ position: "absolute", left: half - 2, top: 0, width: 4, height: H, background: C.accent }} />
      {/* 글자 대비 확보용 하단 그림자 */}
      <div style={{ position: "absolute", left: 0, bottom: 0, width: half, height: 420, background: "linear-gradient(transparent, rgba(11,13,18,0.92))" }} />
      <div style={{ position: "absolute", left: SAFE_X, top: SAFE_Y, fontSize: TYPE.chapter, fontWeight: 700, letterSpacing: 1 }}>Project Virtual</div>
      <ProofBadge seconds={HOOK.time} style={{ right: SAFE_X, top: SAFE_Y }} />
      <div style={{ position: "absolute", left: SAFE_X, bottom: SAFE_Y + 40, fontSize: TYPE.headline, fontWeight: 700, lineHeight: 1.25 }}>
        고개를 돌리면<br />아바타가 바로 따라옵니다
      </div>
      <div style={{ position: "absolute", right: half + 40, top: SAFE_Y, textAlign: "right" }}>
        <div style={{ fontSize: TYPE.small, color: C.sub }}>머리 좌우 회전(적용 값)</div>
        <div style={{ fontSize: 88, fontWeight: 700, ...NUMERIC }}>{HOOK.yaw.toFixed(1)}°</div>
      </div>
    </Canvas>
  );
};

// ---- 시안 2: 떨림 필터 비교 ----
// 캐릭터는 가리지 않고, 차이는 화면 바로 아래 띠에서 보여 준다(공간 근접 + 피사체 보호).

const DOTS_WINDOW = [10.75, 11.3];   // 화면 프레임(11.3초)까지 0.55초 동안의 프레임별 고개 방향
const TRACK_RANGE = [5, 40];         // 점 띠의 각도 범위(두 조건 공통 축)

// 프레임마다 점 하나: 점 간격이 곧 프레임 간 이동량이다(고르면 부드럽고, 들쭉날쭉하면 덜컹거린다).
const DirectionDots = ({ rows, color, x, y, w }) => {
  const inside = rows.filter((r) => r.receiving !== 0 && r.time >= DOTS_WINDOW[0] && r.time <= DOTS_WINDOW[1]);
  const px = (yaw) => ((yaw - TRACK_RANGE[0]) / (TRACK_RANGE[1] - TRACK_RANGE[0])) * w;
  return (
    <svg style={{ position: "absolute", left: x, top: y, overflow: "visible" }} width={w} height={40}>
      <line x1={0} x2={w} y1={20} y2={20} stroke={C.line} strokeWidth={2} />
      {inside.map((r, i) => {
        const isLatest = i === inside.length - 1;
        const opacity = 0.35 + (0.65 * i) / Math.max(1, inside.length - 1);
        return <circle key={i} cx={px(r.yaw)} cy={20} r={isLatest ? 13 : 8} fill={color} opacity={opacity}
          stroke={isLatest ? C.text : "none"} strokeWidth={3} />;
      })}
    </svg>
  );
};

// 화면 아래 정보 띠: 판정, 점 띠, 수치.
const FilterBand = ({ x, y, w, rows, color, verdict, moving, still, reductions }) => (
  <div style={{ position: "absolute", left: x, top: y, width: w }}>
    <div style={{ display: "flex", alignItems: "baseline", justifyContent: "space-between" }}>
      <span style={{ fontSize: TYPE.label, fontWeight: 700, color }}>{verdict}</span>
      <span style={{ fontSize: TYPE.small, color: C.sub }}>고개 방향 · 프레임마다 점 하나</span>
    </div>
    <DirectionDots rows={rows} color={color} x={0} y={70} w={w} />
    <div style={{ position: "absolute", top: 140, left: 0, display: "flex", gap: 48, fontSize: TYPE.small, color: C.sub, ...NUMERIC }}>
      <span>프레임 간 이동량 변화 <b style={{ color: C.text, fontSize: 36 }}>{moving}°</b>{reductions ? <b style={{ color }}> {reductions[0]}</b> : null}</span>
      <span>정지 떨림 <b style={{ color: C.text, fontSize: 36 }}>{still}°/s</b>{reductions ? <b style={{ color }}> {reductions[1]}</b> : null}</span>
    </div>
  </div>
);

const FilterFrame = ({ values }) => {
  const panelW = (W - SAFE_X * 2 - GAP) / 2;
  const top = SAFE_Y + 76;
  const panelH = 640;
  const bandY = top + panelH + 36;
  const pct = (before, after) => `-${Math.round(((before - after) / before) * 100)}%`;
  return (
    <Canvas>
      <ChapterTag number="02" name="품질 · 떨림 필터" />
      <ProofBadge seconds={DOTS_WINDOW[1]} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <Panel src={frameFile(FILTER.off.run, FILTER.off.frame)} label="필터 끔" tone={C.warn} x={SAFE_X} y={top} w={panelW} h={panelH} />
      <Panel src={frameFile(FILTER.on.run, FILTER.on.frame)} label="필터 켬 (One Euro)" active x={SAFE_X + panelW + GAP} y={top} w={panelW} h={panelH} />
      <FilterBand x={SAFE_X + 8} y={bandY} w={panelW - 16} rows={values[FILTER.off.run] ?? []} color={C.warn} verdict="덜컹거림"
        moving={FILTER.movingBefore} still={FILTER.before} />
      <FilterBand x={SAFE_X + panelW + GAP + 8} y={bandY} w={panelW - 16} rows={values[FILTER.on.run] ?? []} color={C.accent} verdict="부드러움"
        moving={FILTER.movingAfter} still={FILTER.after}
        reductions={[pct(FILTER.movingBefore, FILTER.movingAfter), pct(FILTER.before, FILTER.after)]} />
    </Canvas>
  );
};

// ---- 시안 3: 원격 동기화 3분할 ----

const RemoteFrame = ({ values }) => {
  const panelW = (W - SAFE_X * 2 - GAP * 2) / 3;
  const panelH = Math.round(panelW * 9 / 16);
  const top = SAFE_Y + 76;
  const chartY = top + panelH + 130;
  const t = REMOTE.client.time;
  const hostTime = t + REMOTE.offset;
  const arrowY = top + panelH / 2;
  return (
    <Canvas>
      <ChapterTag number="03" name="원격 · Photon Fusion 동기화" />
      <ProofBadge seconds={t} style={{ right: SAFE_X, top: SAFE_Y - 6 }} />
      <Panel label="사람" x={SAFE_X} y={top} w={panelW} h={panelH}>
        <div style={{ position: "absolute", inset: 0, display: "flex", alignItems: "center", justifyContent: "center", fontSize: TYPE.small, color: C.sub }}>얼굴 촬영 자리</div>
      </Panel>
      <Panel src={frameFile(REMOTE.host.run, REMOTE.host.frame)} label="호스트 PC" x={SAFE_X + panelW + GAP} y={top} w={panelW} h={panelH} />
      <Panel src={frameFile(REMOTE.client.run, REMOTE.client.frame)} label="원격 PC" active x={SAFE_X + (panelW + GAP) * 2} y={top} w={panelW} h={panelH} />
      {[1, 2].map((i) => (
        <div key={i} style={{ position: "absolute", left: SAFE_X + (panelW + GAP) * i - GAP / 2 - 18, top: arrowY - 18, width: 36, height: 36,
          borderRadius: 18, background: C.accent, color: C.bg, fontSize: 26, fontWeight: 800, display: "flex", alignItems: "center", justifyContent: "center" }}>›</div>
      ))}
      {/* 같은 실제 시각을 두 화면 아래에 함께 표기 */}
      <div style={{ position: "absolute", left: SAFE_X + panelW + GAP, top: top + panelH + 14, fontSize: TYPE.small, color: C.sub, ...NUMERIC }}>
        두 PC 화면을 같은 실제 시각으로 맞춤 (호스트 {clock(hostTime)} = 원격 {clock(t)})
      </div>
      <div style={{ position: "absolute", left: SAFE_X, top: chartY - 64, fontSize: TYPE.small, color: C.sub }}>머리 좌우 각도 - 호스트와 원격 PC (같은 시계로 정렬)</div>
      <LineChart x={SAFE_X + 80} y={chartY} w={1100} h={250} from={t - 4} to={t + 1} min={-60} max={60} unit="°" ticks={[-50, 0, 50]}
        series={[
          { rows: values[REMOTE.host.run] ?? [], key: "yaw", shift: REMOTE.offset, color: C.muted, width: 8 },
          { rows: values[REMOTE.client.run] ?? [], key: "yaw", color: C.accent, width: 4 },
        ]} />
      <Legend items={[[C.muted, "호스트"], [C.accent, "원격 PC"]]} style={{ left: SAFE_X + 80, top: chartY + 270 }} />
      <div style={{ position: "absolute", left: SAFE_X + 1300, top: chartY - 60, display: "flex", flexDirection: "column", gap: 30 }}>
        {[["0.1초", "화면 간 지연 (원격 웹캠 45초 실측)"], ["1.0 KB/s", "아바타 동기화 송신량"], ["10%", "입력 손실에도 동작 유지"]].map(([v, d]) => (
          <div key={v}>
            <div style={{ fontSize: 64, fontWeight: 800, color: C.text, lineHeight: 1.05, ...NUMERIC }}>{v}</div>
            <div style={{ fontSize: TYPE.small, color: C.sub }}>{d}</div>
          </div>
        ))}
      </div>
    </Canvas>
  );
};

const Root = () => (
  <>
    <Still id="Hook" component={HookFrame} width={W} height={H} />
    <Still id="Filter" component={FilterFrame} width={W} height={H} defaultProps={{ values: {} }}
      calculateMetadata={() => loadRuns([FILTER.off.run, FILTER.on.run])} />
    <Still id="Remote" component={RemoteFrame} width={W} height={H} defaultProps={{ values: {} }}
      calculateMetadata={() => loadRuns([REMOTE.host.run, REMOTE.client.run])} />
  </>
);

registerRoot(Root);
