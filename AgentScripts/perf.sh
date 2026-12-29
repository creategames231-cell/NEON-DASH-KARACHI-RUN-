# perf.sh <label> <width> <height> <graphics 0-2> : frame times of the Windows development build
cd "$(dirname "$0")/../Builds"; mkdir -p perf; f="$(cygpath -m "$PWD")/perf/$1.txt"; rm -f "$f"
timeout 55 ./Windows/NeonDash.exe -screen-width $2 -screen-height $3 -screen-fullscreen 0 -perf "$f" -graphics $4 $6 >/dev/null 2>&1; head -${5:-12} "$f"; echo
