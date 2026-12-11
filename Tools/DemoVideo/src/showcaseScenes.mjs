// 시연 영상 1차본(Showcase)의 장면 순서·길이와 재생 구간 계산 (순수 로직, React·Remotion 의존 없음).
// 장(章): 입력 -> 품질 -> 원격 -> 방송 -> 구조. 실제 녹화는 같은 녹화를 재생한 캡처 프레임을 쓴다.
import { alignedTime, FPS, pickWindow, rowAt } from "./timeline.mjs";

export const SHOWCASE_SCENES = [
  { id: "hook", seconds: 7 },
  { id: "iphone", seconds: 7 },
  { id: "filter", seconds: 9 },
  { id: "dropout", seconds: 7 },
  { id: "remote", seconds: 13 },
  { id: "loss", seconds: 6 },
  { id: "camera", seconds: 6 },
  { id: "props", seconds: 8 },
  { id: "alpha", seconds: 8 },
  { id: "warudo", seconds: 7 },
  { id: "architecture", seconds: 7 },
  { id: "end", seconds: 5 },
];

export const SHOWCASE_RUNS = ["hook_live", "avatar_filter_on", "avatar_filter_off", "avatar_dropout",
  "net_loss0_host", "net_loss0_client", "net_loss10_client", "net_camera_client",
  "net_props_host", "net_props_client", "alpha_send"];

// 필터 장면: 1배속 구간 뒤 같은 구간을 느리게 다시 보여 준다(화면에 배속 표기).
// 녹화(live-20261211-161028.txt): 13초 왼쪽 -40°, 14초 오른쪽 +23°, 16초 아래 -48°로 빠르게 돌리는 구간
export const FILTER_PLAY = { start: 11.5, seconds: 5 };
export const FILTER_REPLAY = { start: 13.1, span: 1.5 };    // 13.86초 가장 빠른 회전 앞뒤 1.5초를 남은 시간 동안 재생
// 원격 장면: 1배속 뒤, 가장 빠르게 고개를 돌린 순간 앞뒤를 느리게 다시 보여 두 화면의 지연을 드러낸다.
export const REMOTE_PLAY = { seconds: 6, lead: 4 };
export const REMOTE_REPLAY_SPAN = 1.4;
const LAG_SEARCH = { max: 0.4, step: 1 / 60 };              // 지연 탐색 범위(초)
// 도입: iPhone 실시간 입력으로 찍은 아바타 화면(hook_live)과 같은 순간의 iFacialMocap 화면 녹화를 나란히 둔다.
export const HOOK_START = 34.5;                             // 37.6초 왼쪽 -59°, 38.8초 오른쪽 +49° 회전 포함
// iPhone 화면 녹화가 PC 캡처보다 먼저 시작한 시간(초). 두 녹화의 입 벌림 신호를 상관 비교해 측정(상관 0.72).
export const HOOK_PHONE_OFFSET = 17.8167;
export const CAMERA_START = 17.0;                           // 19.0초에 카메라 전환(원격 화면 프레임 차이로 확인)
export const DROPOUT_START = 81.0;                          // 82초 왼쪽 -51°, 83.6초 오른쪽 +44°로 멈춘 채 83.9초 입력 끊김(끊김 조건만 녹화를 여기서 끝냄)
export const PROPS_START = 11.15;                           // 원격 화면 기준 11.65초 음식 4개 던지기(첫 명중 약 12.05초), 14.65초 쓰다듬기
export const WARUDO_START = 6.0;                            // Warudo 창 녹화(warudo_video/warudo.mp4)에서 고개를 크게 돌리는 구간(녹화 약 12~19초)

export const showcaseFrames = (scene) => Math.round(scene.seconds * FPS);
export const showcaseTotal = () => SHOWCASE_SCENES.reduce((sum, scene) => sum + showcaseFrames(scene), 0);

/** 멈춰 있을 때 떨림(°/s, 중앙값)의 필터 전후 값과 감소율(%). 측정이 없으면 null. */
export function jitterSummary(metrics) {
  const before = metrics.avatar?.filter_off?.still_median;
  const after = metrics.avatar?.filter_on?.still_median;
  const isMeasured = typeof before === "number" && typeof after === "number" && before > 0;
  return isMeasured ? { before, after, percent: Math.round(((after - before) / before) * 100) } : null;
}

/** 느린 재생 배속: 구간 길이 / 재생 시간. */
export const replayRate = (sceneSeconds) => FILTER_REPLAY.span / (sceneSeconds - FILTER_PLAY.seconds);

/** 머리를 가장 크게 돌린 순간이 장면 lead초 지점에 오도록 시작 시각을 정한다(기록 범위 안으로 제한). */
export function peakStart(rows, seconds, lead) {
  if (rows.length === 0) return 0;
  const peak = rows.reduce((best, r) => (Math.abs(r.yaw) > Math.abs(best.yaw) ? r : best), rows[0]);
  const last = rows[rows.length - 1].time;
  return Math.max(0, Math.min(last - seconds, peak.time - lead));
}

/** 같은 녹화를 재생한 다른 실행본에서, 클라이언트 시각 t와 같은 녹화 위치의 시각(호스트 대비 접속 지연 차이 보정). */
export function sameRecordingTime(t, starts, fromRun, toRun) {
  const lag = (run) => (starts[`${run}_client`] - starts[`${run}_host`]) / 1000;
  const isKnown = [fromRun, toRun].every((run) => starts[`${run}_client`] && starts[`${run}_host`]);
  return isKnown ? t + lag(fromRun) - lag(toRun) : t;
}

/** from~to 사이에서 고개 좌우 각도가 가장 빠르게 바뀐 시각(초). 기록이 모자라면 구간 가운데. */
export function fastestTurn(rows, from, to) {
  const inside = rows.filter((r) => r.time >= from && r.time <= to);
  let best = { time: (from + to) / 2, speed: -1 };
  for (let i = 1; i < inside.length; i += 1) {
    const dt = inside[i].time - inside[i - 1].time;
    const speed = dt > 0 ? Math.abs(inside[i].yaw - inside[i - 1].yaw) / dt : 0;
    if (speed > best.speed) best = { time: (inside[i].time + inside[i - 1].time) / 2, speed };
  }
  return best.time;
}

/**
 * 원격 화면이 호스트보다 몇 초 늦게 따라오는지 추정한다(같은 실제 시각 기준).
 * 원격 시각 t의 고개 각도와 호스트 시각 t + shift - lag의 각도 차이가 가장 작은 lag를 고른다.
 */
export function estimateLag(hostRows, clientRows, shift, from, to) {
  const samples = clientRows.filter((r) => r.time >= from && r.time <= to);
  if (samples.length === 0 || hostRows.length === 0) return null;
  let best = { lag: 0, error: Infinity };
  for (let lag = 0; lag <= LAG_SEARCH.max + 1e-9; lag += LAG_SEARCH.step) {
    const error = samples.reduce((sum, r) => sum + Math.abs(r.yaw - rowAt(hostRows, r.time + shift - lag).yaw), 0) / samples.length;
    if (error < best.error) best = { lag, error };
  }
  return best.lag;
}

/** 실행본 기록에서 장면별 시작 시각을 정한다. 호스트는 같은 실제 시각, 다른 조건은 같은 녹화 위치로 맞춘다. */
export function planShowcase(values, starts) {
  const scene = (id) => SHOWCASE_SCENES.find((s) => s.id === id).seconds;
  const client = values.net_loss0_client ?? [];
  const remote = peakStart(client, REMOTE_PLAY.seconds, REMOTE_PLAY.lead);
  const hasStarts = starts.net_loss0_client && starts.net_loss0_host;
  const remoteHost = hasStarts ? alignedTime(remote, starts.net_loss0_client, starts.net_loss0_host) : remote;
  const turn = fastestTurn(client, remote, remote + REMOTE_PLAY.seconds);
  const remoteReplay = turn - REMOTE_REPLAY_SPAN / 2;
  const loss = peakStart(values.net_loss0_client ?? [], scene("loss"), 4);
  return {
    // 도입(같은 녹화의 실시간 캡처)·필터 장면과 같은 동작을 다시 보여 주지 않는다.
    iphone: pickWindow(values.avatar_filter_on ?? [], scene("iphone"), {
      avoid: [[HOOK_START, HOOK_START + scene("hook")], [FILTER_PLAY.start, FILTER_PLAY.start + FILTER_PLAY.seconds]],
    }),
    remote,
    remoteHost,
    remoteReplay,
    remoteLag: hasStarts ? estimateLag(values.net_loss0_host ?? [], client, remoteHost - remote, remote, remote + REMOTE_PLAY.seconds) : null,
    loss,
    lossTen: sameRecordingTime(loss, starts, "net_loss0", "net_loss10"),
    camera: CAMERA_START,
    props: PROPS_START,
    propsHost: starts.net_props_client && starts.net_props_host
      ? alignedTime(PROPS_START, starts.net_props_client, starts.net_props_host) : PROPS_START,
    warudo: WARUDO_START,
  };
}
