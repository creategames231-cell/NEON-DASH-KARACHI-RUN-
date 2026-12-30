# play.sh <entry>... : start play mode, run probes, stop.
# Features.Begin switches the keyboard off. The Editor remembers that after play mode, so it is always switched on again, also when this script is cut short.
finish() {
  unity command editor.playmode stop --result-only >/dev/null 2>&1
  unity command script eval 'foreach (var d in UnityEngine.InputSystem.InputSystem.devices) if (!d.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(d); var k = UnityEngine.InputSystem.Keyboard.current; return "keyboard on again: " + (k == null || k.enabled);' --timeout 30 --result-only
}
trap finish EXIT; trap 'exit 1' INT TERM
unity command console clear --result-only >/dev/null 2>&1
unity command editor.playmode start --result-only >/dev/null 2>&1
for i in $(seq 1 20); do timeout 20 unity command editor status --result-only 2>&1 | grep -q '"playMode": "playing"' && break; sleep 1; done
for e in Features.Begin "$@"; do case $e in *.*) ;; *) e=Probe.$e;; esac; unity command script run --file AgentScripts/${e%%.*}.cs --entry $e --timeout 90 --result-only 2>&1 | grep -E "\"result\"|rror" | cut -c1-9000 | head -5; done
unity command console status --result-only 2>&1 | grep -E 'consoleErrors|consoleWarn'
