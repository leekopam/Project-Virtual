import { Composition, registerRoot, staticFile } from "remotion";

import { DemoVideo } from "./DemoVideo.jsx";
import { Showcase } from "./Showcase.jsx";
import { planShowcase, SHOWCASE_RUNS, showcaseTotal } from "./showcaseScenes.mjs";
import { FPS, parseValues, planScene, SCENES, totalFrames } from "./timeline.mjs";

// 캡처 원본(Tools/DemoCapture/run_captures.py가 public/session에 남김)의 기록·수치로 장면별 구간을 정한다.
// 원본이 없으면 빈 기록으로 장면 틀만 보여 준다.
async function fetchText(file) {
  const response = await fetch(staticFile(`session/${file}`));
  return response.ok ? response.text() : null;
}

async function loadProps() {
  const metricsText = await fetchText("metrics.json");
  const metrics = metricsText ? JSON.parse(metricsText) : {};
  // 노트북 표시 지연은 캡처 스크립트 밖에서 잰 값이라 별도 파일에 둔다(없으면 생략).
  const latencyText = await fetchText("latency.json");
  if (latencyText) metrics.latency = JSON.parse(latencyText);
  const runs = [...new Set(SCENES.flatMap((scene) => scene.runs ?? []))];
  const values = {};
  for (const run of runs) {
    const text = await fetchText(`${run}/values.csv`);
    values[run] = text ? parseValues(text) : [];
  }
  const scenes = SCENES.map((scene) => planScene(scene, values, metrics.starts ?? {}));
  return { props: { scenes, values, metrics } };
}

const EMPTY_PROPS = { scenes: SCENES.map((scene) => planScene(scene, {}, {})), values: {}, metrics: {} };

// 시연 영상 1차본(Showcase): 같은 캡처 원본에서 필요한 실행본 기록만 읽는다.
async function loadShowcaseProps() {
  const metricsText = await fetchText("metrics.json");
  const metrics = metricsText ? JSON.parse(metricsText) : {};
  const values = {};
  for (const run of SHOWCASE_RUNS) {
    const text = await fetchText(`${run}/values.csv`);
    values[run] = text ? parseValues(text) : [];
  }
  // metrics.json에 없는 실행본(소품 캡처)은 summary.txt의 시작 시각으로 호스트·원격을 맞춘다.
  const starts = { ...(metrics.starts ?? {}) };
  for (const run of ["net_props_host", "net_props_client"]) {
    const summary = starts[run] ? null : await fetchText(`${run}/summary.txt`);
    const match = summary?.match(/start_unix_ms=(\d+)/);
    if (match) starts[run] = Number(match[1]);
  }
  return { props: { values, metrics, plan: planShowcase(values, starts) } };
}

const SHOWCASE_EMPTY = { values: {}, metrics: {}, plan: planShowcase({}, {}) };

const Root = () => (
  <>
  <Composition id="Showcase" component={Showcase} width={1920} height={1080} fps={FPS} durationInFrames={showcaseTotal()}
    defaultProps={SHOWCASE_EMPTY} calculateMetadata={() => loadShowcaseProps()} />
  <Composition id="Demo" component={DemoVideo} width={1920} height={1080} fps={FPS} durationInFrames={totalFrames(SCENES)}
    defaultProps={EMPTY_PROPS} calculateMetadata={() => loadProps()} />
  </>
);

registerRoot(Root);
