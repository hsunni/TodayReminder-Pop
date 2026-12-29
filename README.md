# 今日提醒 TodayReminder

Windows 桌面小工具：開機時問你今天要完成哪些事，並按時跳出視窗提醒你。

![今日提醒的主視窗、小工具和提醒視窗](docs/screenshot.png)

## 下載安裝

1. 到 [Releases](https://github.com/hsunni/TodayReminder-Pop/releases/latest) 下載 `TodayReminder-Setup.exe`。
2. 雙擊執行。只會安裝給目前的使用者，不需要系統管理員權限。
3. 如果跳出「Windows 已保護您的電腦」，是因為這個程式沒有付費的數位簽章。確認檔案是從這個頁面下載的，再決定是否按「其他資訊」>「仍要執行」。

需要 Windows 10（1903 以後）或 Windows 11。更舊的 Windows 10 要先裝 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48)，安裝程式會檢查。

第一次執行後，開機會自動啟動，可以在選單（三條線）>「設定」關掉。

- **更新**：執行新版的安裝檔就好，任務和設定都會保留。
- **移除**：Windows 設定 > 應用程式 > 今日提醒。會問你要不要連任務資料一起刪除，預設保留。

## 功能

- 開機、睡眠喚醒、解鎖時詢問今天的任務，並列出之前沒做完的。
- 直接打字就能設定時間，例如 `15:00 交報告`、`下午3點半 開會`、`30分鐘後 收衣服`、`每30分鐘 喝水`。
- 沒有時間的任務每隔一陣子提醒，每件都能自己調整間隔。
- 可以標記「進行中」，提醒會變少。
- 右上角的小工具顯示今天的進度，長度跟著任務數量，寬度可以拖拉調整；太長的任務滑鼠停一下會用提示框顯示全名；可以切換日期看以前的 todo。
- 可以和 Google 日曆雙向同步（選用）。
- 可以連結 Thunderbird：把標星號的信變成任務，也能在 Thunderbird 看今天的 todo（選用）。

完整說明在 [installer/使用說明.txt](installer/使用說明.txt)，安裝後也在程式的資料夾裡。

## 連結 Google 日曆（選用）

不連結也能使用全部的提醒功能。這個專案沒有提供共用的 Google 登入，要連結的人需要用自己的帳號建立一個，免費，也不用送審：

1. 到 [Google Auth Platform](https://console.cloud.google.com/auth/overview/personal) 用「個人」模式建立專案，類型選「電腦版應用程式」，下載 JSON 檔。
2. 在同一個專案[啟用 Google Calendar API](https://console.cloud.google.com/apis/library/calendar-json.googleapis.com)。
3. 在今日提醒的選單選「連結 Google 日曆」>「選擇 JSON 檔並登入」，用建立專案的那個帳號登入。

JSON 檔等於你的鑰匙，不要傳給別人，也不要放進 issue。

## 連結 Thunderbird（選用）

在今日提醒的選單選「連結 Thunderbird」>「開始連結」，照畫面把附加元件拖進 Thunderbird（128 或更新的版本）。之後把信標上星號，或按「加入今天 todo」，就會變成今天的任務。

## 隱私

- 任務存在你電腦的 `%APPDATA%\TodayReminder`，沒有連結 Google 就不會上傳到任何地方。
- 連結 Thunderbird 時，附加元件只會把信件主旨交給這台電腦上的今日提醒，不會交出信件內文。
- 連結 Google 後只會寫入另外建立的「今日提醒」日曆，程式看不到你其他的日曆。連結 Thunderbird 後，成為任務的信件主旨也會一起同步。登入憑證用 Windows 的 DPAPI 加密，存在你的電腦。

## 自己編譯

C# / WPF / .NET Framework 4.8。在 Linux 上需要 `dotnet-sdk-8.0` 和 `nsis`：

```bash
installer/build.sh            # 產生 dist/TodayReminder-Setup.exe
dotnet run --project tests    # 規則測試
```

安裝程式的測試（`installer/test.sh`）和畫面測試（`uitests/run.sh`）在 Wine 裡執行，需要 wine-mono 8.1.0。兩者都透過 `tools/wine.sh` 執行 Wine。

## 授權

[MIT](LICENSE)。數字字形取自 Barlow Condensed，依 [SIL Open Font License](src/fonts/OFL.txt) 使用。
