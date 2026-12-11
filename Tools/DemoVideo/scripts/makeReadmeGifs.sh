#!/usr/bin/env bash
# 렌더된 시연 영상에서 README용 GIF를 장면별로 잘라 만듦.
# 사용: bash scripts/makeReadmeGifs.sh [입력 mp4] [출력 폴더]
# 장면 시작·길이(초)는 showcaseScenes.mjs의 SHOWCASE_SCENES 순서를 따름(90초 기준).
# 장면 전환 효과가 섞이지 않도록 앞뒤 0.3초씩 잘라 냄.
set -euo pipefail
IN="${1:-out/showcase_v16.mp4}"
OUT="${2:-../../Media/Readme}"
WIDTH=720
FPS=12
mkdir -p "$OUT"

# 이름 시작초 길이초
SCENES=(
  "01-iphone-input 0.3 6.4"
  "02-filter 14.3 8.4"
  "03-dropout 23.3 6.4"
  "04-remote-sync 30.3 12.4"
  "05-packet-loss 43.3 5.4"
  "06-camera-switch 49.3 5.4"
  "07-props 55.3 7.4"
  "08-transparent-obs 63.3 7.4"
  "09-warudo-vmc 71.3 6.4"
)

for row in "${SCENES[@]}"; do
  read -r name start dur <<< "$row"
  # 팔레트를 장면마다 따로 만들어 색 띠를 줄임.
  ffmpeg -v error -y -ss "$start" -t "$dur" -i "$IN" -filter_complex \
    "fps=${FPS},scale=${WIDTH}:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle" \
    "$OUT/$name.gif"
  echo "$OUT/$name.gif $(du -k "$OUT/$name.gif" | cut -f1)KB"
done
