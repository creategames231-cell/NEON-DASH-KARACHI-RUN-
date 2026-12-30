# Run the EditMode tests and print the counts and the failures.
cd "$(dirname "$0")/.."; L=$(mktemp)
unity command script eval --result-only 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); return 1;' >/dev/null 2>&1
timeout 590 unity command test run --mode EditMode --timeout 580 --save --result-only > $L 2>&1
echo "passed $(grep -c '"Passed"' $L) failed $(grep -c '"Failed"' $L)"; grep -A3 '"Failed"\|"code"' $L | cut -c1-420 | head -60; rm $L
