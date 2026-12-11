import assert from "node:assert/strict";
import test from "node:test";

import { estimateLag, fastestTurn, jitterSummary, peakStart, planShowcase, PROPS_START, replayRate, sameRecordingTime, showcaseTotal, SHOWCASE_SCENES } from "./showcaseScenes.mjs";

const rows = (yaws) => yaws.map((yaw, i) => ({ time: i, yaw, pitch: 0, roll: 0, receiving: 1 }));

test("peakStart는 가장 크게 돌린 순간을 장면 lead초 지점에 둔다", () => {
  assert.equal(peakStart(rows([0, 1, 2, 30, 1, 0, 0, 0, 0, 0, 0, 0]), 5, 2), 1);
});

test("peakStart는 기록 범위를 벗어나지 않는다", () => {
  assert.equal(peakStart(rows([50, 0, 0, 0, 0, 0, 0]), 4, 3), 0);
  assert.equal(peakStart(rows([0, 0, 0, 0, 0, 0, -50]), 4, 1), 2);
  assert.equal(peakStart([], 4, 1), 0);
});

test("sameRecordingTime은 실행본별 접속 지연 차이만큼 시각을 옮긴다", () => {
  const starts = { a_host: 1000, a_client: 7000, b_host: 50000, b_client: 58000 };
  // a는 호스트보다 6초 늦게, b는 8초 늦게 접속: 같은 녹화 위치는 b에서 2초 이르다.
  assert.equal(sameRecordingTime(20, starts, "a", "b"), 18);
});

test("sameRecordingTime은 시작 기록이 없으면 그대로 둔다", () => {
  assert.equal(sameRecordingTime(20, {}, "a", "b"), 20);
});

test("planShowcase는 기록이 없어도 장면 틀을 만든다", () => {
  const plan = planShowcase({}, {});
  assert.deepEqual(Object.keys(plan).sort(), ["camera", "iphone", "loss", "lossTen", "props", "propsHost", "remote", "remoteHost", "remoteLag", "remoteReplay", "warudo"]);
});

test("jitterSummary는 필터 전후 떨림과 감소율을 낸다", () => {
  assert.deepEqual(jitterSummary({ avatar: { filter_off: { still_median: 2.28 }, filter_on: { still_median: 1.01 } } }),
    { before: 2.28, after: 1.01, percent: -56 });
  assert.equal(jitterSummary({}), null);
});

test("필터 다시 보기 배속은 1보다 느리다", () => {
  const filter = SHOWCASE_SCENES.find((s) => s.id === "filter");
  assert.ok(replayRate(filter.seconds) < 1);
});

test("전체 길이는 장면 길이 합과 같다", () => {
  assert.equal(showcaseTotal(), Math.round(SHOWCASE_SCENES.reduce((sum, s) => sum + s.seconds, 0) * 30));
});

test("planShowcase는 소품 캡처의 호스트 시각을 원격 접속 지연만큼 늦춘다", () => {
  const plan = planShowcase({}, { net_props_host: 1000, net_props_client: 7066 });
  assert.equal(plan.props, PROPS_START);
  assert.ok(Math.abs(plan.propsHost - (PROPS_START + 6.066)) < 1e-9);
  assert.equal(planShowcase({}, {}).propsHost, PROPS_START);
});

const sweep = (lag) => Array.from({ length: 120 }, (_, i) => ({ time: i / 30, yaw: 40 * Math.sin((i / 30 - lag) * 3) }));

test("estimateLag는 원격이 늦게 따라오는 시간을 찾는다", () => {
  const lag = estimateLag(sweep(0), sweep(0.1), 0, 1, 3);
  assert.ok(Math.abs(lag - 0.1) < 0.02, `추정 ${lag}`);
  assert.equal(estimateLag([], sweep(0), 0, 1, 3), null);
});

test("fastestTurn은 각도가 가장 빠르게 바뀐 순간을 고른다", () => {
  const rows = [0, 1, 2, 3, 4].map((i) => ({ time: i, yaw: i < 2 ? 0 : i === 2 ? 50 : 55 }));
  assert.equal(fastestTurn(rows, 0, 4), 1.5);
  assert.equal(fastestTurn([], 2, 4), 3);
});
