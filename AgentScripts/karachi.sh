# Recompile, rebuild the Karachi level, open it. Prints only the outcome. Stops when the code does not compile.
cd "$(dirname "$0")/.."
unity command script eval --result-only 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); return 1;' >/dev/null 2>&1
o=$(bash AgentScripts/wait.sh); echo "$o" | grep -E '"status"|error' | head
echo "$o" | grep -q "error CS" && exit 1
timeout 300 unity command script eval --timeout 290 --result-only 'UnityEditor.AssetDatabase.DesiredWorkerCount = 1; return NeonDash.EditorTools.KarachiBuilder.BuildAll();' 2>&1 | head -c 1500
