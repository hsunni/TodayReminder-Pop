#!/bin/bash
# 用法：installer/build.sh [輸出資料夾]。需要 dotnet-sdk-8.0 和 nsis。
# EXE=路徑 可以改用已經編譯好的 TodayReminder.exe。
set -e
cd "$(dirname "$0")"
out=$(realpath -m "${1:-../dist}"); mkdir -p "$out"
if [ -z "$EXE" ]; then
  dotnet build ../src -c Release -v q
  EXE=../src/bin/Release/net48/TodayReminder.exe
fi
# 環境變數很多時 makensis 3.09 會當掉（Segmentation fault），所以用乾淨的環境執行。
env -i PATH="$PATH" LANG=C.UTF-8 makensis -V2 -INPUTCHARSET UTF8 "-DEXE=$(realpath "$EXE")" "-DOUT=$out/TodayReminder-Setup.exe" installer.nsi
ls -l "$out"
