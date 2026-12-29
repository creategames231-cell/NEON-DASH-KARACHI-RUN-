# sheet.sh <out.jpg> <cols> <cell width> <png>... : contact sheet of screenshots
o=$1; c=$2; w=$3; shift 3; FF=$(find "$LOCALAPPDATA/Microsoft/WinGet" -name ffmpeg.exe | head -1); d=$(mktemp -d); d=$(cygpath -m "$d"); i=10
for f in "$@"; do "$FF" -v error -y -i "$f" -vf "scale=$w:-2,crop=$w:min(ih\,$w*2/3)" $d/$i.png & i=$((i+1)); done; wait
"$FF" -v error -y -start_number 10 -i $d/%02d.png -vf "tile=${c}x$(( ($# + c - 1) / c ))" -frames:v 1 "$o"; rm -r "$d"
