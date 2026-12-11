import { useEffect, useRef } from "react";
import { AbsoluteFill, cancelRender, continueRender, delayRender, getRemotionEnvironment, Img, staticFile, useCurrentFrame } from "remotion";

import { findLayoutIssues } from "./layoutCheck.mjs";
import { parseValues } from "./timeline.mjs";

// 시연 영상 공통 디자인 토큰과 부품(정지 시안 styleframes.jsx와 영상 Showcase.jsx가 함께 쓴다).

// 디자인 토큰 - 1920x1080, 안전 영역은 EBU R 95 그래픽 5%(좌우 96px, 상하 54px).
export const W = 1920;
export const H = 1080;
export const SAFE_X = 96;
export const SAFE_Y = 54;
export const GAP = 24;
export const FONT = "'Noto Sans KR', 'Malgun Gothic', sans-serif";
export const C = {
  bg: "#0B0D12",
  surface: "#141821",
  line: "rgba(255,255,255,0.10)",
  text: "#F2F4F8",
  sub: "#A3ACBD",      // bg 대비 약 8:1
  muted: "#6B7385",    // 그래프 보조선·꺼짐 상태 전용(글자에는 쓰지 않음)
  accent: "#7AA2FF",
  live: "#FF5A5F",
  warn: "#FFB454",     // 문제 상태(필터 끔 등). 색만으로 구분하지 않도록 판정 문구를 함께 쓴다
};
export const TYPE = { headline: 72, label: 40, chapter: 32, stat: 120, unit: 40, small: 36 };  // small: 보조 글자 최소 크기(HD 화면 글자 26~30 TV 라인 기준)
export const NUMERIC = { fontVariantNumeric: "tabular-nums" };

export const frameFile = (run, frame) => staticFile(`session/${run}/${String(frame).padStart(5, "0")}.jpg`);
export const clock = (seconds) => {
  const m = Math.floor(seconds / 60);
  const s = (seconds % 60).toFixed(2).padStart(5, "0");
  return `${String(m).padStart(2, "0")}:${s}`;
};

export async function loadRuns(runs) {
  const values = {};
  for (const run of runs) {
    const response = await fetch(staticFile(`session/${run}/values.csv`));
    values[run] = response.ok ? parseValues(await response.text()) : [];
  }
  return { props: { values } };
}

// ---- 공통 부품 ----

export const Canvas = ({ children }) => (
  <AbsoluteFill style={{ background: C.bg, fontFamily: FONT, color: C.text, wordBreak: "keep-all" }}>
    <LayoutGuard>{children}</LayoutGuard>
  </AbsoluteFill>
);

// 매 프레임 글자 배치를 검사한다. 렌더 중 문제가 있으면 렌더를 멈추고, Studio에서는 콘솔에 알린다.
// 글자를 담아야 하는 상자는 data-fit 속성으로 표시한다.
const LayoutGuard = ({ children }) => {
  const ref = useRef(null);
  const frame = useCurrentFrame();
  // 배치가 끝난 다음 그리기 시점에 재야 크기가 0으로 읽히지 않는다. 검사가 끝날 때까지 프레임 캡처를 붙잡아 둔다.
  useEffect(() => {
    const handle = delayRender("글자 배치 검사");
    let released = false;
    const release = () => { if (!released) { released = true; continueRender(handle); } };
    const id = requestAnimationFrame(() => {
      const width = ref.current?.getBoundingClientRect().width ?? 0;
      // 크기를 못 재면 NaN 비교가 모두 거짓이 되어 검사가 조용히 통과하므로 실패로 처리한다.
      const issues = width > 0 ? findLayoutIssues(collectTexts(ref.current), { left: 0, top: 0, right: W, bottom: H }) : ["화면 크기를 잴 수 없음"];
      if (issues.length > 0) {
        const error = new Error(`프레임 ${frame} 글자 배치 오류\n${issues.join("\n")}`);
        if (getRemotionEnvironment().isRendering) cancelRender(error);
        else console.error(error.message);
      }
      release();
    });
    return () => { cancelAnimationFrame(id); release(); };
  }, [frame]);
  return <div ref={ref} style={{ position: "absolute", inset: 0 }}>{children}</div>;
};

// 글자 조각마다 캔버스 기준 영역, 담는 상자 영역, 줄 수를 모은다(Studio 확대·축소 배율 보정).
const collectTexts = (root) => {
  const base = root.getBoundingClientRect();
  const scale = base.width / W;
  const toCanvas = (r) => ({ left: (r.left - base.left) / scale, top: (r.top - base.top) / scale, right: (r.right - base.left) / scale, bottom: (r.bottom - base.top) / scale });
  const texts = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const text = node.textContent.trim();
    if (!text) continue;
    const range = document.createRange();
    range.selectNodeContents(node);
    const lineRects = [...range.getClientRects()].filter((r) => r.width > 0);
    if (lineRects.length === 0) continue;
    const box = node.parentElement.closest("[data-fit]");
    texts.push({ text, rect: toCanvas(range.getBoundingClientRect()), box: box ? toCanvas(box.getBoundingClientRect()) : undefined,
      lines: new Set(lineRects.map((r) => Math.round(r.top / scale))).size });
  }
  return texts;
};

// 실제 녹화 장면에만 붙이는 증거 배지: 무편집·배속 여부와 녹화 시각.
export const ProofBadge = ({ seconds, mode = "녹화 재생", note = "무편집", speed = "1.0배속", style }) => (
  <div data-fit style={{ position: "absolute", display: "flex", alignItems: "center", gap: 14, padding: "10px 20px", borderRadius: 999,
    background: "rgba(11,13,18,0.78)", border: `1px solid ${C.line}`, fontSize: TYPE.small, color: C.text, ...style }}>
    <span style={{ width: 14, height: 14, borderRadius: 7, background: C.live }} />
    <span>{mode} · {note} · {speed}</span>
    {typeof seconds === "number" ? <span style={{ color: C.sub, ...NUMERIC }}>{clock(seconds)}</span> : null}
  </div>
);

export const ChapterTag = ({ number, name }) => (
  <div style={{ position: "absolute", left: SAFE_X, top: SAFE_Y, display: "flex", alignItems: "baseline", gap: 16, fontSize: TYPE.chapter }}>
    <span style={{ color: C.accent, fontWeight: 700, ...NUMERIC }}>{number}</span>
    <span style={{ color: C.text, fontWeight: 500 }}>{name}</span>
  </div>
);

export const Pill = ({ children, active }) => (
  <span style={{ padding: "8px 20px", borderRadius: 999, fontSize: TYPE.small, fontWeight: 600,
    background: active ? C.accent : "rgba(11,13,18,0.78)", color: active ? C.bg : C.text,
    border: active ? "none" : `1px solid ${C.line}` }}>{children}</span>
);

// 캡처 화면 패널: 라벨은 화면 바로 위 안쪽에 붙인다(공간 근접 원칙).
export const Panel = ({ src, label, active, tone, verdict, x, y, w, h, children }) => (
  <div data-fit style={{ position: "absolute", left: x, top: y, width: w, height: h, borderRadius: 20, overflow: "hidden",
    background: C.surface, border: `${tone || active ? 3 : 1}px solid ${tone ?? (active ? C.accent : C.line)}` }}>
    {src ? <Img src={src} style={{ width: "100%", height: "100%", objectFit: "cover" }} /> : null}
    {label ? <div style={{ position: "absolute", left: 20, top: 20 }}><Pill active={active}>{label}</Pill></div> : null}
    {verdict ? (
      <div style={{ position: "absolute", right: 20, top: 20, padding: "8px 20px", borderRadius: 999, fontSize: TYPE.small, fontWeight: 700,
        background: tone ?? C.accent, color: C.bg }}>{verdict}</div>
    ) : null}
    {children}
  </div>
);

// 시간에 따른 값 그래프. series: [{ rows, key, shift, color, width }]
export const LineChart = ({ x, y, w, h, series, from, to, until = to, min, max, unit, ticks, cursor }) => {
  const px = (t) => ((t - from) / (to - from)) * w;
  const py = (v) => h - ((v - min) / (max - min)) * h;
  return (
    <svg style={{ position: "absolute", left: x, top: y, overflow: "visible" }} width={w} height={h}>
      {ticks.map((v) => (
        <g key={v}>
          <line x1={0} x2={w} y1={py(v)} y2={py(v)} stroke={C.line} strokeWidth={1} />
          <text x={-16} y={py(v) + 9} fill={C.sub} fontSize={TYPE.small} textAnchor="end" style={NUMERIC}>{v}{unit}</text>
        </g>
      ))}
      {series.map((s) => {
        const points = s.rows
          .map((r) => [r.time - (s.shift ?? 0), r[s.key]])
          .filter(([t]) => t >= from && t <= until)  // until: 영상에서 지금까지 그린 구간
          .map(([t, v]) => `${px(t).toFixed(1)},${py(v).toFixed(1)}`)
          .join(" ");
        return <polyline key={s.color} points={points} fill="none" stroke={s.color} strokeWidth={s.width ?? 4} strokeLinejoin="round" />;
      })}
      {typeof cursor === "number" ? <line x1={px(cursor)} x2={px(cursor)} y1={0} y2={h} stroke={C.text} strokeWidth={2} strokeDasharray="6 6" /> : null}
    </svg>
  );
};

export const Legend = ({ items, style }) => (
  <div style={{ position: "absolute", display: "flex", gap: 32, fontSize: TYPE.small, color: C.sub, ...style }}>
    {items.map(([color, name]) => (
      <span key={name} style={{ display: "flex", alignItems: "center", gap: 10 }}>
        <span style={{ width: 28, height: 4, borderRadius: 2, background: color }} />{name}
      </span>
    ))}
  </div>
);
