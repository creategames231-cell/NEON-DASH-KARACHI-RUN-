# Recompile, rebuild the Karachi level, open it. Prints only the outcome.
cd "$(dirname "$0")/.."
unity command script eval --result-only 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); return 1;' >/dev/null 2>&1
bash AgentScripts/wait.sh | grep -E '"status"|error' | head
timeout 300 unity command script eval --timeout 290 --result-only 'return NeonDash.EditorTools.KarachiBuilder.BuildAll();' 2>&1 | head -c 1500
