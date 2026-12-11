import { AbsoluteFill, Still, registerRoot } from "remotion";

import { FONT, SAFE_X, SAFE_Y } from "./design.jsx";

// OBS 시연용 방송 배경(1920x1080). 아바타는 OBS에서 Spout 소스(1920x1080, 원래 크기)를 오른쪽으로 240px 옮겨 얹으므로,
// 글자는 왼쪽 위(팔이 지나가는 y 760 위쪽)에만 둔다.
// 렌더: npx remotion still src/broadcastBackdrop.jsx Backdrop out/obs/backdrop.png
// 채팅은 화면 구성을 보여 주기 위한 예시 문구이며 실제 시청자 채팅이 아니다.

const CHAT_W = 440;
const CHATS = [
  ["별빛고양이", "안녕하세요!"],
  ["새벽코딩", "표정이 진짜 자연스럽네요"],
  ["하늘정원", "고개 돌릴 때 하나도 안 끊겨요"],
  ["모카라떼", "웹캠으로도 되나요?"],
];

const Backdrop = () => (
  <AbsoluteFill style={{ fontFamily: FONT, background: "linear-gradient(160deg, #23465A 0%, #1B3445 55%, #142633 100%)", overflow: "hidden" }}>
    {/* 창문 빛: 아바타 뒤쪽을 밝혀 머리카락 윤곽이 배경과 분리되게 한다 */}
    <div style={{ position: "absolute", left: 880, top: 90, width: 640, height: 820, borderRadius: "320px 320px 24px 24px",
      background: "linear-gradient(180deg, rgba(255,226,190,0.55), rgba(255,226,190,0.12))" }} />
    <div style={{ position: "absolute", left: 1196, top: 90, width: 8, height: 820, background: "rgba(20,38,51,0.35)" }} />
    <div style={{ position: "absolute", left: 880, top: 470, width: 640, height: 8, background: "rgba(20,38,51,0.35)" }} />
    {/* 바닥과 선반 */}
    <div style={{ position: "absolute", left: 0, top: 900, width: 1920, height: 180, background: "rgba(10,20,28,0.45)" }} />
    <div style={{ position: "absolute", left: 1700, top: 380, width: 180, height: 14, borderRadius: 7, background: "rgba(255,226,190,0.25)" }} />
    <div style={{ position: "absolute", left: 1730, top: 300, width: 60, height: 80, borderRadius: 12, background: "rgba(122,162,255,0.35)" }} />
    <div style={{ position: "absolute", left: 1806, top: 330, width: 44, height: 50, borderRadius: 22, background: "rgba(255,180,84,0.35)" }} />

  </AbsoluteFill>
);

// 방송 제목과 채팅은 OBS에서 아바타 위 층에 얹는다(실제 방송처럼 머리카락이 채팅 뒤로 지나가게).
// 렌더: npx remotion still src/broadcastBackdrop.jsx ChatOverlay out/obs/chat.png --image-format=png
const ChatOverlay = () => (
  <AbsoluteFill style={{ fontFamily: FONT, background: "transparent" }}>
    {/* 방송 제목 */}
    <div style={{ position: "absolute", left: SAFE_X, top: SAFE_Y, padding: "14px 26px", borderRadius: 16,
      background: "rgba(10,20,28,0.6)", color: "#F2F4F8", fontSize: 36, fontWeight: 700 }}>오늘의 잡담 방송</div>

    {/* 채팅 */}
    <div style={{ position: "absolute", left: SAFE_X, top: 200, width: CHAT_W, display: "flex", flexDirection: "column", gap: 18 }}>
      {CHATS.map(([name, text]) => (
        <div key={name} style={{ padding: "16px 22px", borderRadius: 18, background: "rgba(10,20,28,0.62)" }}>
          <div style={{ fontSize: 26, color: "#FFB454", fontWeight: 700 }}>{name}</div>
          <div style={{ fontSize: 34, color: "#F2F4F8", marginTop: 4, wordBreak: "keep-all" }}>{text}</div>
        </div>
      ))}
    </div>
  </AbsoluteFill>
);

registerRoot(() => (
  <>
    <Still id="Backdrop" component={Backdrop} width={1920} height={1080} />
    <Still id="ChatOverlay" component={ChatOverlay} width={1920} height={1080} />
  </>
));
