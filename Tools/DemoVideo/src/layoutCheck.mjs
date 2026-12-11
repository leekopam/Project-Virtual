// 화면 글자 배치 검사. 렌더 중 모든 프레임에서 호출해 글자가 화면·상자 밖으로 나가거나 너무 많이 감기는 것을 막는다.
// 좌표는 모두 1920x1080 캔버스 기준 { left, top, right, bottom }.

export const MAX_LINES = 2;      // 한 글 묶음은 2줄까지 (Netflix 한국어 자막 기준)
const TOLERANCE = 0.5;           // 글꼴 반올림 오차

const isOutside = (inner, outer) =>
  inner.left < outer.left - TOLERANCE || inner.right > outer.right + TOLERANCE ||
  inner.top < outer.top - TOLERANCE || inner.bottom > outer.bottom + TOLERANCE;

// texts: [{ text, rect, box?, lines }] - box는 글자를 담아야 하는 상자(data-fit 표시)의 영역
export function findLayoutIssues(texts, canvas) {
  const issues = [];
  for (const { text, rect, box, lines } of texts) {
    if (isOutside(rect, canvas)) issues.push(`화면 밖: ${text}`);
    if (box && isOutside(rect, box)) issues.push(`상자 밖: ${text}`);
    if (lines > MAX_LINES) issues.push(`${lines}줄로 감김: ${text}`);
  }
  return issues;
}
