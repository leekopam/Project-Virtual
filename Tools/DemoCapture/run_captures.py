"""시연 영상 원본 캡처(작업계획서 B2).

캡처 빌드(DemoCapture.exe)와 네트워크 확인 빌드(NetworkSmoke.exe)를 화면 없이(-batchmode) 조건별로 실행하고,
결과(프레임 JPG, values.csv, summary.txt, 로그)와 요약 수치(metrics.json)를 Remotion 입력 폴더에 모은다.
결과 폴더는 Git 제외(Tools/DemoVideo/public/session/).

사용:
  python Tools/DemoCapture/run_captures.py --demo <DemoCapture.exe 폴더> --smoke <NetworkSmoke.exe 폴더> [--only avatar|network]

빌드 만들기(Unity를 닫은 상태):
  Unity.exe -batchmode -quit -projectPath . -executeMethod DemoCaptureBuilder.Build -capture-build-output <폴더>
  Unity.exe -batchmode -quit -projectPath . -executeMethod FacialMocapNetworkSmokeBuilder.Build -smoke-output <폴더>
"""
import argparse
import csv
import json
import math
import re
import shutil
import statistics
import subprocess
import sys
import time
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SESSION = REPO / "Tools" / "DemoVideo" / "public" / "session"
# 실기기 연속 녹화(프로젝트 Recordings 폴더, Git 제외). 4초 구간을 이어 붙인 motion_check.txt는
# 구간 경계마다 고개가 12ms 만에 최대 52도 튀어 시연에 쓰지 않는다.
RECORDING = "live-20261211-161028.txt"
START_GUARD = 0.8                # 첫 패킷 직후 필터가 따라붙는 시간(움직임 지표에서 제외)
STILL_WINDOW = (22.0, 28.5)      # 정면을 보고 가만히 있는 시간대(떨림 비교)
# 끊김 조건은 녹화를 이 시각에서 끝내 재생한다(앞부분은 원본 그대로). 녹화 끝(84.9초)은 이미 정면·입 닫힘이라
# 복귀가 드러나지 않으므로, 고개를 오른쪽 약 44도로 멈춘 83.6~84.0초 사이에서 입력을 끊는다.
DROPOUT_CUT_SECONDS = 83.95
DROPOUT_RECORDING = RECORDING.replace(".txt", "-dropout.txt")
PROCESS_TIMEOUT = 180            # 실행본 하나의 최대 대기(초): 85초 녹화 + 실행·종료 여유
CLIENT_DELAY_SECONDS = 8         # 호스트 세션이 열린 뒤 클라이언트 접속
CAMERA_CYCLE_SECONDS = 6
CLIENT_SECONDS = 44           # 클라이언트 접속에 약 15초가 걸려 실제 아바타 화면은 약 29초
HOST_SECONDS = CLIENT_DELAY_SECONDS + CLIENT_SECONDS + 4
CLIENT_BACKGROUND = "solidcolor"  # 원격 PC만 단색 배경: 두 화면이 서로 다른 실행본임을 영상에서 구분

# (이름, 추가 인자, 캡처 초): 같은 녹화를 조건만 바꿔 재생한다.
AVATAR_RUNS = [
    ("filter_on", ["-capture-filter", "1", "-capture-loss", "0", "-capture-loop", "0"], 85),
    ("filter_off", ["-capture-filter", "0", "-capture-loss", "0", "-capture-loop", "0"], 85),
    ("loss10", ["-capture-filter", "1", "-capture-loss", "10", "-capture-loop", "0"], 85),
    ("dropout", ["-capture-filter", "1", "-capture-loss", "0", "-capture-loop", "0"], 90),
]
# (이름, 입력 손실 %, 카메라 순환 여부): 손실 비교는 카메라를 고정해야 같은 화면끼리 비교된다.
NETWORK_RUNS = [("loss0", 0, False), ("loss10", 10, False), ("camera", 0, True)]


def run_avatar(demo_dir: Path):
    exe = demo_dir / "DemoCapture.exe"
    write_dropout_recording(demo_dir / "Recordings" / DROPOUT_RECORDING)
    for name, extra, seconds in AVATAR_RUNS:
        out = fresh(SESSION / f"avatar_{name}")
        recording = DROPOUT_RECORDING if name == "dropout" else RECORDING
        args = [str(exe), "-batchmode", "-capture-out", str(out), "-capture-seconds", str(seconds),
                "-capture-recording", recording, *extra, "-logFile", str(out / "player.log")]
        code = subprocess.run(args, timeout=PROCESS_TIMEOUT).returncode
        check(code == 0, f"avatar_{name} 실행 실패(종료 코드 {code})")
        print(f"avatar_{name}: {read_summary(out)['frames']}프레임")


def run_network(smoke_dir: Path):
    exe = smoke_dir / "NetworkSmoke.exe"
    shutil.copy(REPO / "Recordings" / RECORDING, smoke_dir / "Recordings" / RECORDING)
    for name, loss, cycles_camera in NETWORK_RUNS:
        host_out = fresh(SESSION / f"net_{name}_host")
        client_out = fresh(SESSION / f"net_{name}_client")
        camera_args = ["-smoke-camera-cycle", str(CAMERA_CYCLE_SECONDS)] if cycles_camera else []
        host = subprocess.Popen([str(exe), "-batchmode", "-smoke-seconds", str(HOST_SECONDS + 4), "-smoke-loss", str(loss),
                                 "-capture-out", str(host_out), "-capture-seconds", str(HOST_SECONDS), "-capture-recording", RECORDING,
                                 "-logFile", str(host_out / "player.log")])
        try:
            time.sleep(CLIENT_DELAY_SECONDS)
            client = subprocess.run([str(exe), "-batchmode", "-fusion-mode", "client", "-smoke-seconds", str(CLIENT_SECONDS + 2),
                                     *camera_args, "-broadcast-background", CLIENT_BACKGROUND,
                                     "-capture-out", str(client_out), "-capture-seconds", str(CLIENT_SECONDS),
                                     "-logFile", str(client_out / "player.log")], timeout=PROCESS_TIMEOUT)
            check(client.returncode == 0, f"net_{name} 클라이언트 실행 실패")
            check(host.wait(timeout=PROCESS_TIMEOUT) == 0, f"net_{name} 호스트 실행 실패")
        finally:
            if host.poll() is None:
                host.kill()
                host.wait()  # 로그 파일 잠금이 풀린 뒤 다음 조건을 시작한다.
        print(f"net_{name}: 호스트 {read_summary(host_out)['frames']} / 클라이언트 {read_summary(client_out)['frames']}프레임")


def fresh(folder: Path) -> Path:
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    return folder


def check(condition: bool, message: str):
    if not condition:
        sys.exit(f"[캡처] {message}")


def read_summary(folder: Path) -> dict:
    summary = folder / "summary.txt"
    check(summary.exists(), f"{folder.name}에 summary.txt가 없습니다(실행본이 끝까지 돌지 않음).")
    return dict(line.split("=", 1) for line in summary.read_text(encoding="utf-8").splitlines() if "=" in line)


def read_values(folder: Path) -> list:
    with open(folder / "values.csv", newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def head_speeds(rows, keep, is_sample=lambda r: r["receiving"] == "1"):
    """표본 사이 머리 각속도(도/초). 기본은 수신 중 표본만 쓴다."""
    samples = [(float(r["time_s"]), float(r["head_pitch"]), float(r["head_yaw"]), float(r["head_roll"]))
               for r in rows if is_sample(r)]
    speeds = []
    for (t0, *a), (t1, *b) in zip(samples, samples[1:]):
        if t1 > t0 and keep(t1):
            speeds.append(math.dist(a, b) / (t1 - t0))
    return speeds


def is_warming_up(t: float) -> bool:
    return t < START_GUARD


def percentile(values, q):
    ordered = sorted(values)
    return ordered[min(len(ordered) - 1, int(q * len(ordered)))]


def motion_metrics(folder: Path) -> dict:
    """표본이 없으면 해당 값은 None(자막에서 수치 생략)."""
    rows = read_values(folder)
    still = head_speeds(rows, lambda t: STILL_WINDOW[0] <= t <= STILL_WINDOW[1])
    moving = head_speeds(rows, lambda t: not is_warming_up(t))
    return {"still_median": round(statistics.median(still), 2) if still else None,
            "moving_p95": round(percentile(moving, 0.95), 1) if moving else None,
            "moving_max": round(max(moving), 1) if moving else None}


def is_complete(folder: Path) -> bool:
    """실행본이 끝까지 돌아 결과를 남긴 폴더인지(실패로 남은 빈 폴더 제외)."""
    return (folder / "summary.txt").exists() and (folder / "values.csv").exists()


def recovery_metrics(folder: Path, last_packet_seconds: float) -> dict:
    """반복을 끈 재생이 끝난 뒤 끊김 판정·기본 표정 이행이 시작된 시각."""
    rows = read_values(folder)
    first_lost = next((float(r["time_s"]) for r in rows if float(r["time_s"]) > last_packet_seconds and r["receiving"] == "0"), None)
    check(first_lost is not None, f"{folder.name}: 녹화가 끝난 뒤 끊김 표본이 없습니다(캡처 시간이 녹화보다 짧거나 반복 재생).")
    return {"last_packet_s": last_packet_seconds, "recovery_start_s": first_lost,
            "delay_s": round(first_lost - last_packet_seconds, 2)}


def has_avatar(row) -> bool:
    return row["receiving"] != "0" and any(float(row[k]) != 0 for k in ("head_pitch", "head_yaw", "head_roll"))


NET_PATTERN = re.compile(r"지연\(RTT\): (\d+)ms.*?송신 ([\d.]+)KB/s / 수신 ([\d.]+)KB/s.*?프레임당최대머리변화=([\d.]+)도")


def network_metrics(folder: Path) -> dict:
    lines = [m.groups() for m in NET_PATTERN.finditer((folder / "player.log").read_text(encoding="utf-8", errors="replace"))]
    check(bool(lines), f"{folder.name} 로그에 접속 통계가 없습니다(세션 미접속).")
    rtts = [int(g[0]) for g in lines]
    # 원격 화면에는 공급원이 없어 수신 상태가 -1이다. 아바타가 생긴 뒤(머리 값이 0이 아닌) 표본의 p95를 비교 지표로 쓴다.
    # 최대값은 녹화가 처음으로 돌아갈 때의 점프가 지배해 조건 차이가 드러나지 않는다.
    speeds = head_speeds(read_values(folder), lambda t: True, has_avatar)
    return {"head_speed_p95": round(percentile(speeds, 0.95), 1) if speeds else None, "rtt_min": min(rtts), "rtt_max": max(rtts), "sent_kbps": float(lines[-1][1]),
            "received_kbps": float(lines[-1][2]), "max_head_step": float(lines[-1][3])}


def dropout_lines() -> list:
    lines = (REPO / "Recordings" / RECORDING).read_text(encoding="utf-8").rstrip().splitlines()
    return [line for line in lines if int(line.split("\t", 1)[0]) <= DROPOUT_CUT_SECONDS * 1000]


def write_dropout_recording(path: Path):
    path.write_text("\n".join(dropout_lines()) + "\n", encoding="utf-8")


def last_packet_seconds() -> float:
    return int(dropout_lines()[-1].split("\t", 1)[0]) / 1000


def add_start(metrics: dict, folder: Path):
    start = read_summary(folder).get("start_unix_ms")
    if start is not None:
        metrics["starts"][folder.name] = int(start)


def write_metrics():
    metrics = {"avatar": {}, "network": {}, "starts": {}}
    for name, _, _ in AVATAR_RUNS:
        folder = SESSION / f"avatar_{name}"
        if is_complete(folder):
            metrics["avatar"][name] = motion_metrics(folder)
            add_start(metrics, folder)
    dropout = SESSION / "avatar_dropout"
    if is_complete(dropout):
        metrics["avatar"]["dropout"].update(recovery_metrics(dropout, last_packet_seconds()))
    for name, _, _ in NETWORK_RUNS:
        for role in ("host", "client"):
            folder = SESSION / f"net_{name}_{role}"
            if is_complete(folder):
                metrics["network"][folder.name] = network_metrics(folder)
                add_start(metrics, folder)
    (SESSION / "metrics.json").write_text(json.dumps(metrics, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps(metrics, ensure_ascii=False, indent=1))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--demo", type=Path, help="DemoCapture.exe가 있는 폴더")
    parser.add_argument("--smoke", type=Path, help="NetworkSmoke.exe가 있는 폴더")
    parser.add_argument("--only", choices=["avatar", "network", "metrics"])
    options = parser.parse_args()
    check((REPO / "Recordings" / RECORDING).exists(), f"Recordings/{RECORDING}이 없습니다.")

    if options.only in (None, "avatar"):
        check(options.demo is not None, "--demo 폴더를 지정하세요.")
        run_avatar(options.demo)
    if options.only in (None, "network"):
        check(options.smoke is not None, "--smoke 폴더를 지정하세요.")
        run_network(options.smoke)
    write_metrics()


if __name__ == "__main__":
    main()
