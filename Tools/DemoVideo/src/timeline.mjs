// 장면 순서·길이와 캡처 프레임 선택 계산 (순수 로직, React·Remotion 의존 없음).
// 캡처 원본(Tools/DemoCapture/run_captures.py)은 실행 중 저장 속도가 달라 프레임 간격이 일정하지 않으므로,
// 영상 시각을 values.csv의 time_s에 맞춰 가장 가까운 프레임을 고른다.
export const FPS = 30;
// 같은 세션의 다른 역할(net_loss0_host / net_loss0_client)만 시계를 맞춘다.
const ROLE_SUFFIX = /_(host|client)$/;

// PRD 7장 순서: 소개 -> 흐름 -> 필터 비교 -> 나란히 화면 -> 손실 -> 카메라 전환 -> 구조 그림.
// 끊김 복귀는 2단계 품질 장면으로 필터 비교 뒤에 둔다.
export const SCENES = [
  { id: "title", part: null, seconds: 4 },
  { id: "flow", part: "흐름", seconds: 10, runs: ["avatar_filter_on"], window: "auto" },
  { id: "filter", part: "떨림 필터", seconds: 9, runs: ["avatar_filter_off", "avatar_filter_on"], start: 1.6 },
  { id: "dropout", part: "끊김 복귀", seconds: 8, runs: ["avatar_dropout"], start: 37.5 },
  // 시청 클라이언트가 접속해 있는 구간에서 고르도록 클라이언트를 기준으로 삼고, 화면은 퍼포머(호스트)를 왼쪽에 둔다.
  { id: "network", part: "원격 동기화", seconds: 12, runs: ["net_loss0_client", "net_loss0_host"], window: "auto", reverse: true },
  { id: "loss", part: "손실 내성", seconds: 10, runs: ["net_loss0_client", "net_loss10_client"], window: "auto" },
  // 클라이언트는 세션 접속(약 15초) 뒤에 아바타가 보이므로 시작 시각을 고정하지 않고 움직임이 있는 구간을 고른다.
  { id: "camera", part: "원격 카메라", seconds: 13, runs: ["net_camera_client"], window: "auto" },
  { id: "architecture", part: "구조", seconds: 8 },
  { id: "end", part: null, seconds: 5 },
];

export const sceneFrames = (scene) => Math.round(scene.seconds * FPS);

export function totalFrames(scenes) {
  return scenes.reduce((sum, scene) => sum + sceneFrames(scene), 0);
}

/** values.csv 본문을 [{time, frame, receiving, pitch, yaw, roll, jaw}] 로 읽는다. */
export function parseValues(text) {
  const [header, ...lines] = text.trim().split(/\r?\n/);
  const names = header.split(",");
  const column = (name) => names.indexOf(name);
  const index = { time: column("time_s"), frame: column("frame"), receiving: column("receiving"),
    pitch: column("head_pitch"), yaw: column("head_yaw"), roll: column("head_roll"), jaw: column("jawOpen") };
  return lines.filter(Boolean).map((line) => {
    const cells = line.split(",").map(Number);
    return Object.fromEntries(Object.entries(index).map(([key, i]) => [key, cells[i]]));
  });
}

/** 시각 t(초)에 가장 가까운 기록 행. rows는 time 오름차순. */
export function rowAt(rows, t) {
  if (rows.length === 0) return null;
  let low = 0;
  let high = rows.length - 1;
  while (low < high) {
    const middle = (low + high) >> 1;
    if (rows[middle].time < t) low = middle + 1;
    else high = middle;
  }
  const previous = rows[Math.max(0, low - 1)];
  return Math.abs(previous.time - t) <= Math.abs(rows[low].time - t) ? previous : rows[low];
}

/**
 * 구간 자동 선택: 길이 seconds 동안 머리 움직임(각도 변화 합)이 가장 큰 시작 시각.
 * 끊김(receiving 0) 표본이 섞인 구간과 처음 skip초(시작 직후 접속 대기)는 고르지 않는다.
 */
export function pickWindow(rows, seconds, { step = 0.5, skip = 1, avoid = [] } = {}) {
  if (rows.length === 0) return 0;
  const end = rows[rows.length - 1].time;
  let best = { start: skip, motion: -1 };
  // avoid: 다른 장면이 이미 보여 주는 [시작, 끝] 구간. 겹치면 같은 동작이 반복되어 보이므로 건너뛴다.
  const overlaps = (start) => avoid.some(([from, to]) => start < to && start + seconds > from);
  for (let start = skip; start + seconds <= end; start += step) {
    if (overlaps(start)) continue;
    const inside = rows.filter((r) => r.time >= start && r.time <= start + seconds);
    if (inside.some((r) => r.receiving === 0)) continue;
    let motion = 0;
    for (let i = 1; i < inside.length; i++) {
      motion += Math.hypot(inside[i].pitch - inside[i - 1].pitch, inside[i].yaw - inside[i - 1].yaw, inside[i].roll - inside[i - 1].roll);
    }
    if (motion > best.motion) best = { start, motion };
  }
  // 기록이 장면보다 짧거나 모든 구간에 끊김이 섞이면 기록 끝에서 장면 길이만큼 앞을 쓴다.
  return best.motion < 0 ? Math.max(0, end - seconds) : best.start;
}

/** 다른 실행본(호스트·클라이언트)을 같은 시계로 맞출 때 기준 실행본 시각 t에 대응하는 대상 실행본 시각. */
export function alignedTime(t, baseStartMs, targetStartMs) {
  return t + (baseStartMs - targetStartMs) / 1000;
}

/**
 * 장면마다 실행본별 시작 시각을 정한다. 첫 실행본이 기준이고, 나머지는 같은 실제 시각으로 맞춘다.
 * 실행본 이름에 host/client가 함께 있으면(나란히 화면) 시계 맞춤, 다른 조건끼리면(손실 0%·10%) 같은 녹화 시각을 쓴다.
 */
export function planScene(scene, valuesByRun, starts) {
  if (!scene.runs) return { ...scene, sources: [] };
  const [base, ...others] = scene.runs;
  const baseStart = scene.window === "auto" ? pickWindow(valuesByRun[base] ?? [], scene.seconds) : scene.start;
  const isSameSession = (run) =>
    ROLE_SUFFIX.test(run) && ROLE_SUFFIX.test(base) && run.replace(ROLE_SUFFIX, "") === base.replace(ROLE_SUFFIX, "");
  const sources = [{ run: base, start: baseStart }].concat(others.map((run) => ({
    run,
    start: isSameSession(run) && starts[run] && starts[base] ? alignedTime(baseStart, starts[base], starts[run]) : baseStart,
  })));
  return { ...scene, sources };
}
