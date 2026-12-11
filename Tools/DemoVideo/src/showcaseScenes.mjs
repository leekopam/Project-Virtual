// 시연 영상 1차본(Showcase)의 장면 순서·길이와 재생 구간 계산 (순수 로직, React·Remotion 의존 없음).
// 장(章): 입력 -> 품질 -> 원격 -> 방송 -> 구조. 실제 녹화는 같은 녹화를 재생한 캡처 프레임을 쓴다.
import { alignedTime, FPS, pickWindow } from "./timeline.mjs";

export const SHOWCASE_SCENES = [
  { id: "hook", seconds: 6 },
  { id: "title", seconds: 3.5 },
  { id: "iphone", seconds: 7 },
  { id: "webcam", seconds: 5 },
  { id: "filter", seconds: 9 },
  { id: "dropout", seconds: 7 },
  { id: "remote", seconds: 10 },
  { id: "loss", seconds: 6 },
  { id: "camera", seconds: 6 },
  { id: "props", seconds: 8 },
  { id: "alpha", seconds: 8 },
  { id: "warudo", seconds: 7 },
  { id: "architecture", seconds: 7 },
  { id: "end", seconds: 5 },
];

export const SHOWCASE_RUNS = ["avatar_filter_on", "avatar_filter_off", "avatar_dropout",
  "net_loss0_host", "net_loss0_client", "net_loss10_client", "net_camera_client",
  "net_props_host", "net_props_client"];

// 필터 장면: 1배속 구간 뒤 같은 구간을 느리게 다시 보여 준다(화면에 배속 표기).
export const FILTER_PLAY = { start: 9.5, seconds: 5 };
export const FILTER_REPLAY = { start: 10.75, span: 1.5 };   // 1.5초 구간을 남은 시간 동안 재생
export const HOOK_START = 5.0;                              // 고개를 크게 돌리는 7.4초 전후
export const CAMERA_START = 15.3;                           // 17.3초에 카메라 전환(1080p 재캡처 프레임 차이로 확인)
export const DROPOUT_START = 37.0;                          // 마지막 패킷 약 40초, 복귀 시작 약 41초
export const PROPS_START = 12.8;                            // 원격 화면 기준 13.8초 던지기, 16.8초 쓰다듬기, 19.9초 던지기
export const WARUDO_START = 5.0;                            // Warudo 창 녹화(warudo_video/warudo.mp4)에서 고개를 크게 돌리는 구간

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

/** 실행본 기록에서 장면별 시작 시각을 정한다. 호스트는 같은 실제 시각, 다른 조건은 같은 녹화 위치로 맞춘다. */
export function planShowcase(values, starts) {
  const scene = (id) => SHOWCASE_SCENES.find((s) => s.id === id).seconds;
  const remote = peakStart(values.net_loss0_client ?? [], scene("remote"), 7);
  const hasStarts = starts.net_loss0_client && starts.net_loss0_host;
  const loss = peakStart(values.net_loss0_client ?? [], scene("loss"), 4);
  return {
    iphone: pickWindow(values.avatar_filter_on ?? [], scene("iphone")),
    remote,
    remoteHost: hasStarts ? alignedTime(remote, starts.net_loss0_client, starts.net_loss0_host) : remote,
    loss,
    lossTen: sameRecordingTime(loss, starts, "net_loss0", "net_loss10"),
    camera: CAMERA_START,
    props: PROPS_START,
    propsHost: starts.net_props_client && starts.net_props_host
      ? alignedTime(PROPS_START, starts.net_props_client, starts.net_props_host) : PROPS_START,
    warudo: WARUDO_START,
  };
}
