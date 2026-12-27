#!/bin/bash
# 用法：run.sh <輸出資料夾>。兩組測試同時跑：畫面、Google 同步（用 fake_google.py 模擬）。
out=$1; rm -rf "$out"; mkdir -p "$out/data" "$out/gdata"
cd "$(dirname "$0")" && dotnet build -c Release -v q 2>&1 | grep -E 'error|warn' | sort -u
win() { echo "Z:$(echo "$1" | tr / '\\')"; }
exe=$(win "$PWD/bin/Release/net48/uitests.exe"); port=8765
python3 fake_google.py $port 2> "$out/fake.txt" & fake=$!
timeout 240 ../tools/wine.sh "$exe" "$(win $out)" "$(win $out/data)" > "$out/log.txt" 2>&1 &  a=$!
timeout 240 ../tools/wine.sh "$exe" "$(win $out)" "$(win $out/gdata)" http://127.0.0.1:$port > "$out/google.txt" 2>&1 & b=$!
wait $a || echo "畫面測試沒有正常跑完"; wait $b || echo "Google 測試沒有正常跑完"; kill $fake
grep -hvE '^ok|^ALSA' "$out/log.txt" "$out/google.txt" | head -${2:-40}; head -20 "$out/fake.txt"
