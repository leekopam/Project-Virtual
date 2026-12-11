import assert from "node:assert/strict";
import test from "node:test";

import { findLayoutIssues } from "./layoutCheck.mjs";

const canvas = { left: 0, top: 0, right: 1920, bottom: 1080 };
const box = { left: 100, top: 100, right: 400, bottom: 300 };
const rect = (left, right) => ({ left, top: 120, right, bottom: 160 });

test("상자 안 두 줄 글자는 통과한다", () => {
  assert.deepEqual(findLayoutIssues([{ text: "입력", rect: rect(120, 380), box, lines: 2 }], canvas), []);
});

test("상자 오른쪽으로 8px 넘친 글자를 잡는다", () => {
  const issues = findLayoutIssues([{ text: "iPhone(iFacialMocap)", rect: rect(120, 408), box, lines: 1 }], canvas);
  assert.deepEqual(issues, ["상자 밖: iPhone(iFacialMocap)"]);
});

test("3줄 이상 감긴 글자와 화면 밖 글자를 잡는다", () => {
  const issues = findLayoutIssues([
    { text: "긴 설명", rect: rect(120, 380), lines: 3 },
    { text: "배지", rect: { left: 1800, top: 10, right: 1930, bottom: 40 }, lines: 1 },
  ], canvas);
  assert.deepEqual(issues, ["3줄로 감김: 긴 설명", "화면 밖: 배지"]);
});
