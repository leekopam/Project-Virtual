import { Composition, registerRoot, staticFile } from "remotion";

import { DemoVideo } from "./DemoVideo.jsx";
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

const Root = () => (
  <Composition id="Demo" component={DemoVideo} width={1920} height={1080} fps={FPS} durationInFrames={totalFrames(SCENES)}
    defaultProps={EMPTY_PROPS} calculateMetadata={() => loadProps()} />
);

registerRoot(Root);
