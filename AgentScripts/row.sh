# row.sh <out.jpg> <height> <png>... : whole screenshots side by side
o=$1; h=$2; shift 2; FF=$(find "$LOCALAPPDATA/Microsoft/WinGet" -name ffmpeg.exe | head -1); a=(); f=""; n=0
for p in "$@"; do a+=(-i "$p"); f+="[$n]scale=-2:$h[v$n];"; n=$((n+1)); done; for i in $(seq 0 $((n-1))); do f+="[v$i]"; done
[ $n = 1 ] && f="[0]scale=-2:$h" || f+="hstack=inputs=$n"
"$FF" -v error -y "${a[@]}" -filter_complex "$f" -frames:v 1 "$o"
