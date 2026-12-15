# MiniMdEditor

[![GitHub Release](https://img.shields.io/github/v/release/mark216tw/win-mdeditor-01)](https://github.com/mark216tw/win-mdeditor-01/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

Windows 10／11 的 Markdown 桌面編輯器。介面使用 WinUI 3，編輯器為 WebView2 內的 CodeMirror 6，預覽由 Markdig 產生 HTML，Word 匯出使用 OpenXML，PDF 使用 WebView2 列印。

- 支援架構：x64、ARM64
- 支援系統：Windows 10 1809（build 17763）以上、Windows 11
- 授權：MIT License

## 功能特色

- 三層介面：系統選單、工具列、文件頁籤。
- 系統選單：檔案（F）、編輯（E）、檢視（V）與視窗（W），提供子選單與快捷鍵；偏好設定位於「檔案」選單。
- 編輯、預覽、並排三種檢視，可拖曳調整分割比例，並記住上次比例。
- Markdown 工具列依「行內格式／標題／清單與區塊／插入／檢視切換」分組，全部採用統一的自繪向量圖示；檢視左側提供復原／重做按鈕。
- 編輯器與預覽共用字型大小設定，可用 `Ctrl+=`／`Ctrl+-`／`Ctrl+0` 或 `Ctrl+滑鼠滾輪` 調整；編輯器字型可於偏好設定選擇。
- 開啟、儲存、另存新檔、儲存全部；支援拖放檔案、命令列與檔案關聯開啟。
- 多文件分頁，切換分頁保留各自獨立的復原歷史、游標選取、編輯器與預覽捲動位置；頁籤支援 `Ctrl+Tab` 切換、拖曳重新排序、右鍵選單與中鍵關閉，雙擊頁籤列空白處可新增文件。
- 支援直接 `Ctrl+V` 貼上剪貼簿圖片（自動存至文件 `images/` 資料夾），以及選取單行文字貼上網址自動轉為 `[文字](URL)`。
- 預覽中的工作清單（`- [ ]`）可直接點擊勾選或取消勾選，自動回寫原始碼。
- 預覽支援右鍵選單：複製、全選、複製連結網址、開啟連結與複製圖片網址。
- 原生尋找與取代列：跟隨主題的 WinUI 3 搜尋列與工具列搜尋按鈕，支援大小寫相符、全字相符與規則運算式，即時顯示目前與總相符筆數；編輯、預覽與並排模式皆可搜尋並高亮跳轉，開啟時自動帶入已選取的單行文字。
- 自動暫存工作階段：關閉程式後再次開啟會還原開啟的文件、未儲存內容、使用中分頁、檢視模式，以及各文件上次的編輯器與預覽閱讀位置。
- 啟動時立即套用視窗大小與位置並顯示載入狀態；編輯器就緒後立即顯示文件，預覽 WebView2 於背景初始化，不阻塞編輯；其他工作階段分頁在背景完成。
- 啟動最佳化：程式碼區塊語法高亮與 KaTeX／highlight.js 改為按需載入，縮短首次顯示時間。
- 關閉視窗不會詢問是否儲存；未儲存內容仍保留於工作階段暫存。
- 編輯後復原（Undo）回上次儲存的內容時，頁籤上的未儲存標記會自動消失。
- 最近開啟檔案清單（MRU），可從子選單釘選／移除目前檔案與清除清單。
- 外部檔案變更偵測：開啟期間顯示提示並可重新載入；檔案被刪除或移動時改為提供關閉文件；啟動時若草稿與磁碟版本衝突，提供保留草稿／載入磁碟版本／並排比較；儲存前再次偵測外部變更並提示覆蓋或另存。
- 匯出 PDF（A4）、Word（.docx）與單一 HTML；PDF／HTML 固定使用淺色中性樣式，不隨 App 顯示模式或主題改變。
- 整篇翻譯：透過 OpenAI 相容的 Chat Completions API 翻譯目前文件，完成後另開譯文分頁；只翻自然語言文字，保留 Markdown 結構、程式碼與連結。API Key 儲存在 Windows 認證管理員。
- 提供 `mdeditor-cli.exe` 命令列匯出 Word／HTML／PDF。
- 預覽支援 KaTeX 數學公式（`$...$`、`$$...$$`）與 Mermaid 流程圖／時序圖／類別圖等圖表，完全離線渲染。
- 顯示模式（跟隨系統、淺色、深色）與主題顏色（護眼黃、晨光、薰衣草、森林綠、北歐藍、玫瑰粉）可獨立搭配，預設為護眼黃；「跟隨系統」會在執行期跟隨系統變化。
- 編輯與預覽雙向同步捲動（可停用），並提供可收合的文件大綱側邊欄（`Ctrl+Shift+O`）快速跳轉標題。
- 選用式自動儲存：可在偏好設定啟用，針對已存檔且無外部衝突的文件在停止編輯後或視窗失焦時自動寫回磁碟。
- 檔案關聯：可在偏好設定登錄／解除 `.md`、`.markdown`、`.mdown`、`.mkd`，並開啟 Windows「預設應用程式」設定。
- 記住視窗大小、位置、最大化狀態與編輯／預覽分割比例。
- 可從「視窗」選單將視窗寬度切換為目前螢幕工作區的 60%、80%，或將視窗最大化；比例模式會保留原有高度。
- 單一實例：再次啟動會把檔案帶到既有視窗，並將視窗還原到最前景。
- 保留檔案編碼（UTF-8／UTF-16／UTF-32／系統 ANSI）與 BOM，儲存時保留主要換行格式（LF／CRLF），採原子寫入。
- 狀態列：游標位置（點擊或 `Ctrl+G` 前往指定行）、字數、編碼（點擊切換）、換行格式（點擊切換 LF／CRLF）、儲存狀態，以及快速開啟檔案所在資料夾。

> 使用整篇翻譯時，文件內容會傳送到你在「偏好設定 → 翻譯」設定的 API 端點。請確認該服務的隱私政策；API Key 只會儲存在本機的 Windows 認證管理員。

## 下載與安裝

請至 [Releases](https://github.com/mark216tw/win-mdeditor-01/releases) 下載對應版本的壓縮檔：

| 檔案 | 架構 | 說明 |
| --- | --- | --- |
| `MdEditor-<版本>-win-x64.zip` | x64 | 一般 Intel／AMD 電腦 |
| `MdEditor-<版本>-win-arm64.zip` | ARM64 | Windows on Arm 裝置 |

本專案只提供**非 Self-Contained**（framework-dependent）版本。執行前請先安裝：

1. [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)（`Microsoft.NETCore.App` 10.0，需與 App 相同架構）。
2. [Windows App Runtime 1.8](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads)（Windows App SDK，需與 App 相同架構）。
3. [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)（Windows 11 通常已內建）。

下載 zip 後解壓縮到任意資料夾，執行 `MdEditor.exe` 即可；不需要系統管理員權限。

> 若要改為 Self-Contained 發佈，請參考 [建置與發佈](docs/建置與發佈.md)。

## 命令列匯出

發佈壓縮檔內附 `mdeditor-cli.exe`，可搭配自動化流程匯出檔案：

```powershell
mdeditor-cli.exe export docx note.md
mdeditor-cli.exe export html note.md -o out\note.html
mdeditor-cli.exe export pdf  note.md -o out\note.pdf --force
```

- 未指定 `-o` 時，輸出到輸入檔旁，使用相同主檔名。
- 預設不覆寫既有檔案；需要覆寫時加上 `--force`。
- HTML／PDF 一律使用固定淺色中性樣式，不隨 App 顯示模式或主題改變。
- Word 匯出不需要 WebView2；HTML／PDF 需要 `MdEditor.exe` 與 `mdeditor-cli.exe` 位在同一資料夾，且已安裝 WebView2 Runtime。
- `mdeditor-cli.exe help` 可查看完整用法與結束代碼。

## 快速開始

1. 啟動 `MdEditor.exe`，按 `Ctrl+O` 開啟 Markdown 檔案，或直接將檔案拖進視窗。
2. 按 `Ctrl+1`／`Ctrl+2`／`Ctrl+3` 切換編輯、預覽、並排檢視。
3. 按 `Ctrl+S` 儲存、`Ctrl+Shift+S` 另存新檔。
4. 從「檔案 → 偏好設定」調整主題、字型、同步捲動與檔案關聯。
5. 關閉程式時不會詢問是否儲存，未儲存的內容會自動保留，下次開啟會自動還原。

完整說明請見 [使用指南](docs/使用指南.md)。

## 快捷鍵

| 快捷鍵 | 功能 |
| --- | --- |
| `Ctrl+N` | 新增文件 |
| `Ctrl+O` | 開啟檔案 |
| `Ctrl+S` | 儲存 |
| `Ctrl+Shift+S` | 另存新檔 |
| `Ctrl+W` | 關閉文件 |
| `Ctrl+Shift+T` | 重新開啟關閉的文件 |
| `Ctrl+Tab`／`Ctrl+Shift+Tab` | 下一個／上一個分頁 |
| `Ctrl+,` | 偏好設定 |
| `Ctrl+Z` | 復原 |
| `Ctrl+Y` | 重做 |
| `Ctrl+B` | 粗體（再按一次取消） |
| `Ctrl+I` | 斜體（再按一次取消） |
| `Ctrl+K` | 插入連結 |
| `Ctrl+1`／`Ctrl+2`／`Ctrl+3` | 編輯／預覽／並排 |
| `Ctrl+=`／`Ctrl+-`／`Ctrl+0` | 放大／縮小／重設字型（編輯器與預覽） |
| `Ctrl+滑鼠滾輪` | 放大／縮小字型（編輯器或預覽皆可） |
| `Ctrl+F`／`Ctrl+H` | 尋找／取代（編輯、預覽與並排模式皆可使用） |
| `F3`／`Shift+F3` | 尋找下一個／上一個 |
| `Ctrl+G` | 前往指定行 |
| `Ctrl+Shift+O` | 開啟／關閉文件大綱 |
| `Esc` | 關閉搜尋列 |
| `Alt+F`／`Alt+E`／`Alt+V`／`Alt+W` | 檔案／編輯／檢視／視窗選單 |

## 資料位置

| 內容 | 路徑 |
| --- | --- |
| 使用者設定與最近檔案 | `%LocalAppData%\MdEditor\settings.json` |
| 工作階段暫存 | `%LocalAppData%\MdEditor\drafts\` |
| 記錄檔 | `%LocalAppData%\MdEditor\logs\log-yyyyMMdd.txt` |

## 專案結構

```text
src/MdEditor/             WinUI 3 應用程式（Views、ViewModels、Services、Assets）
src/MdEditor.Core/        平台無關核心（Markdown、檔案、監看、設定、工作階段、Word 匯出）
src/MdEditor.Cli/         命令列匯出工具
tests/MdEditor.Tests/     xUnit 單元測試
web/editor/               CodeMirror 6 編輯器原始碼與打包設定
web/preview/              預覽頁面（Markdig HTML + highlight.js + KaTeX + Mermaid）
docs/                     使用、架構、技術、設計與建置文件
scripts/                  發佈輔助腳本
```

## 開發與建置

需求：.NET 10 SDK（`global.json` 指向 10.0.403）、Node.js 20 以上。

```powershell
npm --prefix web install
npm --prefix web run build
dotnet restore MdEditor.sln
dotnet build MdEditor.sln -c Debug
dotnet test tests\MdEditor.Tests\MdEditor.Tests.csproj -c Debug
dotnet format MdEditor.sln --verify-no-changes
```

發佈（非 Self-Contained，x64 與 ARM64）：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish-release.ps1 -Version 1.0.0
```

詳細流程請見 [建置與發佈](docs/建置與發佈.md)。

## 文件索引

- [使用指南](docs/使用指南.md)
- [系統架構](docs/系統架構.md)
- [技術文件](docs/技術文件.md)
- [系統設計文件](docs/系統設計.md)
- [建置與發佈](docs/建置與發佈.md)
- [開發紀錄](docs/DEV_LOG.md)
- [版本異動](CHANGELOG.md)
- [貢獻指南](CONTRIBUTING.md)
- [安全性政策](SECURITY.md)

## 已知限制

- 檔案關聯註冊在目前使用者（HKCU），Windows 不允許程式自行設定預設，需在「預設應用程式」設定頁選擇一次；程式搬移位置後需重新登錄。
- PDF 匯出固定 A4 與邊界，尚未提供頁面設定。
- 尋找／取代目前為單一文件範圍（支援編輯、預覽與並排模式），尚未提供跨分頁全文搜尋；預覽模式僅支援搜尋與高亮跳轉，取代需在編輯或並排模式使用。
- 預覽基於安全考量預設封鎖遠端圖片與原始 HTML。
- 預覽會移除內容中的 `title` 屬性，因此不顯示連結／縮寫的原生說明提示。
- 預覽中的相對連結與本機圖片（含 Word 匯出嵌入圖片）僅允許存取文件所在資料夾內的檔案，遠端圖片與跨上層目錄路徑會被封鎖或略過。
- 單一檔案載入上限為 50 MB（超過 10 MB 開啟前會先詢問確認）；剪貼簿貼上圖片上限為 20 MB。
- Word 匯出不會排版數學公式或流程圖；數學以 LaTeX 原文、流程圖以程式碼區塊呈現。
- HTML 匯出依賴 WebView2；本機圖片會內嵌為 data URI，檔案可能明顯變大。遠端圖片保留原始網址，KaTeX 字型使用 jsDelivr CDN，離線開啟時公式字型可能退化。
- 預覽中的 Mermaid 圖表與 KaTeX 公式完全離線渲染；Mermaid 套件較大，會在第一份含圖表的文件出現時才載入，因此該次預覽會稍慢。
- `$` 同時是數學分隔符，貨幣寫法（例如 `$5`）可能被誤判；可用 `\$` 跳脫。
- 已存檔且無未儲存變更的文件不保留全文暫存；若檔案在程式關閉後被刪除，將無法從暫存還原內容。
- 尚未在 Windows 10 1809 與 ARM64 實機完整驗證。

## 授權

本專案採用 [MIT License](LICENSE)；第三方開源元件授權聲明請見 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
