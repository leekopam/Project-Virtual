import { AbsoluteFill, Still, registerRoot } from "remotion";

import { FONT } from "./design.jsx";

// OBS 시연용 방송 배경(1920x1080). 아바타는 OBS에서 Spout 소스(1920x1080, 원래 크기)를 가운데(X 0)에 얹는다.
// 글자 없이 창문 빛만 아바타 뒤 가운데에 둔다.
// 렌더: npx remotion still src/broadcastBackdrop.jsx Backdrop out/obs/backdrop.png

const Backdrop = () => (
  <AbsoluteFill style={{ fontFamily: FONT, background: "linear-gradient(160deg, #23465A 0%, #1B3445 55%, #142633 100%)", overflow: "hidden" }}>
    {/* 창문 빛: 아바타 뒤쪽을 밝혀 머리카락 윤곽이 배경과 분리되게 한다 */}
    <div style={{ position: "absolute", left: 640, top: 90, width: 640, height: 820, borderRadius: "320px 320px 24px 24px",
      background: "linear-gradient(180deg, rgba(255,226,190,0.55), rgba(255,226,190,0.12))" }} />
    <div style={{ position: "absolute", left: 956, top: 90, width: 8, height: 820, background: "rgba(20,38,51,0.35)" }} />
    <div style={{ position: "absolute", left: 640, top: 470, width: 640, height: 8, background: "rgba(20,38,51,0.35)" }} />
    {/* 바닥과 선반 */}
    <div style={{ position: "absolute", left: 0, top: 900, width: 1920, height: 180, background: "rgba(10,20,28,0.45)" }} />
    <div style={{ position: "absolute", left: 1700, top: 380, width: 180, height: 14, borderRadius: 7, background: "rgba(255,226,190,0.25)" }} />
    <div style={{ position: "absolute", left: 1730, top: 300, width: 60, height: 80, borderRadius: 12, background: "rgba(122,162,255,0.35)" }} />
    <div style={{ position: "absolute", left: 1806, top: 330, width: 44, height: 50, borderRadius: 22, background: "rgba(255,180,84,0.35)" }} />
  </AbsoluteFill>
);

registerRoot(() => <Still id="Backdrop" component={Backdrop} width={1920} height={1080} />);
