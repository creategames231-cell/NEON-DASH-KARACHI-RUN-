# play.sh <entry>... : start play mode, run probes, stop.
unity command console clear --result-only >/dev/null 2>&1
unity command editor.playmode start --result-only >/dev/null 2>&1
for i in $(seq 1 20); do timeout 20 unity command editor status --result-only 2>&1 | grep -q '"playMode": "playing"' && break; sleep 1; done
for e in Features.Begin "$@"; do case $e in *.*) ;; *) e=Probe.$e;; esac; unity command script run --file AgentScripts/${e%%.*}.cs --entry $e --timeout 90 --result-only 2>&1 | grep -E "\"result\"|rror" | cut -c1-1500 | head -5; done
unity command console status --result-only 2>&1 | grep -E 'consoleErrors|consoleWarn'
unity command editor.playmode stop --result-only >/dev/null 2>&1
