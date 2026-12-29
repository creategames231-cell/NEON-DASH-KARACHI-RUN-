# Recompile and wait for the result.
unity command script recompile --result-only 2>&1 | head -c 200; echo
for i in $(seq 1 60); do
  s=$(timeout 20 unity command script recompile_status --result-only 2>&1)
  echo "$s" | grep -qE '"status": "(completed|up_to_date|failed)"' && break; sleep 1
done
echo "$s" | head -c 4000; echo
