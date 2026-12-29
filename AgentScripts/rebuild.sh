bash AgentScripts/wait.sh | tail -8 | grep -E 'status|rror'
for i in $(seq 1 30); do timeout 20 unity command editor status --result-only 2>&1 | grep -q '"status": "ready"' && break; sleep 1; done
unity command script eval --timeout 170 --result-only 'return NeonDash.EditorTools.NeonCityBuilder.BuildAll();' 2>&1 | head -c 1500; echo
