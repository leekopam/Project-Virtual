import assert from "node:assert/strict";
import { test } from "node:test";

import { alignedTime, FPS, parseValues, pickWindow, planScene, rowAt, SCENES, totalFrames } from "./timeline.mjs";

const row = (time, yaw, receiving = 1) => ({ time, frame: Math.round(time * 10), receiving, pitch: 0, yaw, roll: 0, jaw: 0 });

test("전체 길이는 PRD 7장 기준 1~2분", () => {
  const seconds = totalFrames(SCENES) / FPS;
  assert.ok(seconds >= 60 && seconds <= 120, `${seconds}초`);
});

test("PRD 7장 순서를 지킴", () => {
  const order = SCENES.map((s) => s.id);
  const expected = ["title", "flow", "filter", "network", "loss", "camera", "architecture"];
  const positions = expected.map((id) => order.indexOf(id));
  assert.deepEqual([...positions].sort((a, b) => a - b), positions);
});

test("모든 장면이 3초 이상 머무름 (자막 기준)", () => {
  for (const s of SCENES) assert.ok(s.seconds >= 3, s.id);
});

test("values.csv를 읽고 가장 가까운 프레임을 고름 (간격이 불규칙해도)", () => {
  const rows = parseValues("time_s,frame,receiving,head_pitch,head_yaw,head_roll,jawOpen,eyeBlinkLeft,eyeBlinkRight\n" +
    "0.10,0,1,1,2,3,4,0,0\n0.16,1,1,1,2,3,4,0,0\n0.30,2,0,1,2,3,4,0,0\n");
  assert.equal(rows.length, 3);
  assert.equal(rows[2].receiving, 0);
  assert.equal(rowAt(rows, 0).frame, 0);
  assert.equal(rowAt(rows, 0.2).frame, 1);
  assert.equal(rowAt(rows, 0.24).frame, 2);
  assert.equal(rowAt(rows, 99).frame, 2);
});

test("구간 자동 선택은 움직임이 가장 큰 구간을 고르고 끊김 구간은 피함", () => {
  const rows = [];
  for (let t = 0; t <= 20; t += 0.1) {
    const moving = t >= 6 && t < 9;            // 6~9초에 크게 움직임
    const lost = t >= 14 && t < 15;            // 14~15초 끊김(움직임은 더 크지만 제외)
    rows.push(row(Number(t.toFixed(1)), moving ? Math.sin(t * 6) * 30 : lost ? Math.sin(t * 9) * 90 : 0, lost ? 0 : 1));
  }
  const start = pickWindow(rows, 3);
  assert.ok(start >= 5.5 && start <= 6.5, `start=${start}`);
});

test("호스트·클라이언트 시계 맞춤: 클라이언트가 8초 늦게 시작했으면 호스트 시각은 8초 뒤", () => {
  assert.equal(alignedTime(2, 10_000, 2_000), 10);
  const plan = planScene({ id: "x", seconds: 4, runs: ["net_loss0_client", "net_loss0_host"], start: 2 },
    {}, { net_loss0_client: 10_000, net_loss0_host: 2_000 });
  assert.deepEqual(plan.sources.map((s) => s.start), [2, 10]);
});

test("다른 조건 비교는 같은 녹화 시각을 씀", () => {
  const plan = planScene({ id: "x", seconds: 4, runs: ["net_loss0_client", "net_loss10_client"], start: 3 },
    {}, { net_loss0_client: 1_000, net_loss10_client: 90_000 });
  assert.deepEqual(plan.sources.map((s) => s.start), [3, 3]);
});

test("필터 ON/OFF처럼 따로 실행한 재생은 시작 시각이 달라도 같은 녹화 시각을 씀", () => {
  const plan = planScene({ id: "x", seconds: 4, runs: ["avatar_filter_off", "avatar_filter_on"], start: 1.6 },
    {}, { avatar_filter_off: 1_000, avatar_filter_on: 60_000 });
  assert.deepEqual(plan.sources.map((s) => s.start), [1.6, 1.6]);
});

test("기록이 장면보다 짧으면 기록 끝에서 장면 길이만큼 앞을 고름", () => {
  const rows = [0, 1, 2, 3, 4, 5].map((t) => row(t, t));
  assert.equal(pickWindow(rows, 10), 0);
  const longer = Array.from({ length: 13 }, (_, i) => row(i, 0, 0));
  assert.equal(pickWindow(longer, 4), 8);
});

test("다른 장면이 쓰는 구간과 겹치면 움직임이 커도 건너뜀", () => {
  // 8~10초에 가장 큰 회전, 2~4초에 작은 회전
  const rows = Array.from({ length: 15 }, (_, i) => row(i, i === 9 ? 60 : i === 3 ? 20 : 0));
  assert.ok(pickWindow(rows, 3) >= 6.5);
  const start = pickWindow(rows, 3, { avoid: [[6, 12]] });
  assert.ok(start + 3 <= 6, `start=${start}`);
  assert.ok(start <= 3 && start + 3 >= 3);
});
