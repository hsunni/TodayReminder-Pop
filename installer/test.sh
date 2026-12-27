#!/bin/bash
# 在 Wine 測試安裝、接手免安裝版、升級、移除。用法：installer/test.sh <Setup.exe> <TodayReminder.exe> <wine 包裝指令>
# 會清掉該 Wine 環境裡的今日提醒資料，不要在真的使用環境執行。
setup=$(realpath "$1"); exe=$(realpath "$2"); W=$3
P=${WINEPREFIX:-/tmp/wp}; U=$(ls -d "$P"/drive_c/users/* | grep -v Public | head -1)
I="$U/AppData/Local/Programs/TodayReminder"; D="$U/AppData/Roaming/TodayReminder"
RUN='HKCU\Software\Microsoft\Windows\CurrentVersion\Run'; NET='HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full'
UN='HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\TodayReminder'
TB='HKCU\Software\Mozilla\NativeMessagingHosts\today_reminder'
tb() { run reg query "$TB" | grep -q thunderbird-host.json; }
fail=0
ok() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; fail=1; fi; }
run() { timeout 60 $W "$@" 2>/dev/null; }
auto() { run reg query "$RUN" /v TodayReminder | grep -i TodayReminder.exe; }
alive() { run tasklist | grep -qi '^TodayReminder.exe'; }
start() { ($W "$1" >/dev/null 2>&1 &); for i in $(seq 30); do sleep 1; [ -s "$D/data.json" ] && alive && break; done; sleep 2; }
install() { run "$setup" /S; }
uninstall() { run "$I/Uninstall.exe" /S; for i in $(seq 20); do [ -e "$I" ] || break; sleep .5; done; sleep 1; }
kill_() { run taskkill /F /IM TodayReminder.exe >/dev/null; }
net() { run reg add "$NET" /v Release /t REG_DWORD /d $1 /f >/dev/null; }

kill_; rm -rf "$I" "$D" "$P/drive_c/port"; run reg delete "$RUN" /v TodayReminder /f >/dev/null; run reg delete 'HKCU\Software\TodayReminder' /f >/dev/null
net 461814; install; c=$?
ok "缺 .NET 4.8 時不安裝，傳回 3（$c）" '[ $c = 3 ] && [ ! -e "$I" ]'
net 528040

install; c=$?
ok "全新安裝成功（$c）" '[ $c = 0 ] && cmp -s "$exe" "$I/TodayReminder.exe" && [ -f "$I/使用說明.txt" ]'
ok "開始功能表有捷徑" '[ -n "$(find "$U" "$P/drive_c/ProgramData" -name 今日提醒.lnk)" ]'
ok "解除安裝清單有登記版本" 'run reg query "$UN" /v DisplayVersion | grep -q "[0-9]\.[0-9]"'
ok "還沒執行前不設開機啟動" '[ -z "$(auto)" ]'
start "$I/TodayReminder.exe"
ok "第一次執行後開機啟動指向安裝位置" 'auto | grep -q "Programs.TodayReminder.TodayReminder.exe"'
run reg add "$TB" /ve /d 'C:\users\root\AppData\Roaming\TodayReminder\thunderbird-host.json' /f >/dev/null; echo '{}' > "$D/thunderbird-host.json"
uninstall
ok "移除時清掉 Thunderbird 的登記" '! tb'
ok "移除時關掉程式並刪除檔案" '! alive && [ ! -e "$I" ] && [ -z "$(auto)" ] && ! run reg query "$UN" >/dev/null'
ok "預設保留任務資料" '[ -s "$D/data.json" ]'
install
ok "移除後重裝會恢復開機啟動" 'auto | grep -q "Programs.TodayReminder"'
ok "移除後重裝會接回 Thunderbird" tb
run reg delete "$TB" /f >/dev/null; install
ok "沒連結 Thunderbird 的不會被登記" '! tb'
uninstall; rm -rf "$D"; run reg delete 'HKCU\Software\TodayReminder' /f >/dev/null

mkdir -p "$P/drive_c/port"; cp "$exe" "$P/drive_c/port/"; start "$P/drive_c/port/TodayReminder.exe"
ok "免安裝版執行中，開機啟動指向它" 'alive && auto | grep -q "port.TodayReminder.exe"'
echo marker > "$D/google.dat"; h=$(cat "$D/data.json" "$D/google.dat" | sha256sum)
install
ok "接手免安裝版：舊程式已關閉" '! alive'
ok "接手免安裝版：開機啟動改指新位置" 'auto | grep -q "Programs.TodayReminder" && ! auto | grep -q "port.Today"'
ok "接手免安裝版：任務和 Google 檔案沒變" '[ "$h" = "$(cat "$D/data.json" "$D/google.dat" | sha256sum)" ]'
ok "免安裝版的檔案沒被刪" '[ -f "$P/drive_c/port/TodayReminder.exe" ]'
rm "$D/google.dat"
start "$I/TodayReminder.exe"; echo old >> "$I/使用說明.txt"; install; c=$?
ok "程式執行中也能升級覆蓋（$c）" '[ $c = 0 ] && ! alive && cmp -s "$exe" "$I/TodayReminder.exe" && ! grep -q "^old" "$I/使用說明.txt"'
run reg delete "$RUN" /v TodayReminder /f >/dev/null; install
ok "使用者關掉開機啟動，升級後維持關掉" '[ -z "$(auto)" ]'
run reg add "$RUN" /v TodayReminder /d 'C:\port\TodayReminder.exe' /f >/dev/null; uninstall
ok "移除時不動指向別處的開機啟動" 'auto | grep -q "port.TodayReminder.exe"'
kill_; run reg delete "$RUN" /v TodayReminder /f >/dev/null
exit $fail
