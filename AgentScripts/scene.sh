# Recompile, then rebuild only the scene from the finished prefabs (SceneOnly), or whatever builder method is named.
cd "$(dirname "$0")/.."
unity command script eval --result-only 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); return 1;' >/dev/null 2>&1
o=$(bash AgentScripts/wait.sh); if echo "$o" | grep -q "error CS"; then echo "$o" | grep "error CS" | cut -c1-600 | head; exit 1; fi
for m in "${@:-BuildSceneOnly}"; do timeout 560 unity command script eval --timeout 550 --result-only "UnityEditor.AssetDatabase.DesiredWorkerCount = 1; return NeonDash.EditorTools.KarachiBuilder.$m();" 2>&1 | head -c 700; echo; done
