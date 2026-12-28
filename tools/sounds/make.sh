#!/bin/bash
# Cuts src/TaskbarKitty/Cat/sounds out of the original recordings, which are listed in README.txt there. Needs ffmpeg.
# Usage: tools/sounds/make.sh <folder with the originals>
set -euo pipefail
from="$1"; to="$(cd "$(dirname "$0")/../.." && pwd)/src/TaskbarKitty/Cat/sounds"
# name, original, start, length, filters, loudness
cut() {
  local fade; fade=$(awk "BEGIN { print $4 - $7 }")
  ffmpeg -v error -y -i "$from/$2" -af "aresample=44100,$5,atrim=start=$3:duration=$4,asetpts=PTS-STARTPTS,afade=t=in:d=0.02,afade=t=out:st=$fade:d=$7" -ac 1 -c:a pcm_f32le "$to/$1.tmp.wav"
  local rms; rms=$(ffmpeg -hide_banner -i "$to/$1.tmp.wav" -af volumedetect -f null - 2>&1 | sed -n 's/.*mean_volume: \(.*\) dB/\1/p')
  ffmpeg -v error -y -i "$to/$1.tmp.wav" -af "volume=$(awk "BEGIN { print $6 - ($rms) }")dB,alimiter=limit=0.36:level=0:attack=2:release=40" -ar 22050 -ac 1 -map_metadata -1 -fflags +bitexact -c:a pcm_s16le "$to/$1.wav"
  rm "$to/$1.tmp.wav"
}
# Meows are kept at full quality, and only made as loud as each other.
# number, original, start, length, decibels
meow() {
  ffmpeg -v error -y -i "$from/$2.wav" -af "aresample=44100,highpass=f=120,atrim=start=$3:duration=$4,asetpts=PTS-STARTPTS,afade=t=in:d=0.008,afade=t=out:st=$(awk "BEGIN { print $4 - 0.09 }"):d=0.09,volume=$5dB" \
    -ar 44100 -ac 1 -map_metadata -1 -fflags +bitexact -c:a pcm_s16le "$to/meow$1.wav"
}
meow 1 0098 0.06 0.78 -6.2
meow 2 0098 1.06 0.78 -7.5
meow 3 0098 2.13 0.67 -7.9
meow 4 1891 0.0 1.7 -8.3
meow 5 1898 0.63 0.99 -6.3
meow 6 1890 0.74 1.42 -6.6
meow 7 1900 0.42 1.3 -11.3
meow 8 1902 0.04 1.56 -3.9
cut purr  "cat_purractive_loop.wav"                             0    8.30 "highpass=f=60" -22 0.01
