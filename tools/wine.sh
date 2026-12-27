#!/bin/bash
# 用乾淨的環境變數執行 wine
exec env -i HOME=/root PATH=/usr/bin:/bin WINEPREFIX=${WINEPREFIX:-/tmp/wp} TZ=Asia/Taipei WINEDEBUG=-all DISPLAY=${DISPLAY:-:9} LANG=zh_TW.UTF-8 LC_ALL=zh_TW.UTF-8 WINEDLLOVERRIDES=winemenubuilder.exe=d wine "$@"
