# BarcodeOcean 本地工具（Windows 桌面版）

依據 `barcodeocean.com/zh` 的「一維條碼產生器」與「QR Code 產生器」功能打造的純本地離線 Windows 桌面應用程式（C# / .NET 9），支援常駐系統匣與一鍵複製圖片至剪貼簿。

📖 **[操作手冊](docs/USER_GUIDE.md)**：安裝、各條碼格式規則、批次產生、PDF 排版與常見問題。

## 核心功能

### 1. 一維條碼產生器（完整支援 17 種格式）
- **支援格式**：`CODE-128`、`CODE-128 A`、`CODE-128 B`、`CODE-128 C`、`UCC/EAN-128`、`GTIN-13/EAN-13`、`GTIN-8/EAN-8`、`UPC`、`CODE-39`、`ITF-14`、`MSI`、`MSI-10`、`MSI-11`、`MSI-1010`、`MSI-1110`、`PHARMACODE`、`CODABAR`（具備 GS1 / MSI 檢核碼自動計算與驗證）。
- **參數調整**：條形高度（2~800）、條形寬度（1~10）、上下與左右邊距（0~500）、字元大小（0~120）、字元距離（-20~100）、文字顯示開關、頂部/底部位置、左/中/右對齊、9 種字型與粗體/斜體切換。

### 2. QR Code 產生器
- **外觀與容錯**：尺寸（16~1000）、上下與左右邊距（0~500）、容錯等級（`L 7%` / `M 15%` / `Q 25%` / `H 30%`）、點陣與定位眼圓角風格（`0%` 直角 / `50%` 圓角 / `100%` 圓點）。
- **中心標誌（Logo）**：支援選取本機圖片嵌入 QR Code 正中央（匯出 PNG、SVG、PDF 皆完整保留）。

### 3. 共通進階與批次產生功能
- **即時預覽與尺寸標尺**：支援透明棋盤格預覽與 `px` / `mm` / `cm` / `inch` 即時尺寸標尺換算。
- **色彩設定**：內建 24 色調色盤、HEX 色碼輸入、RGB/HSV 進階選色器與透明背景模式。
- **附加文字**：支援在條碼頂部或底部加入自訂標題文字（17 種中日英字型、粗體/斜體/底線/刪除線、邊距與色彩）。
- **批次產生器（單次最多 2,000 筆）**：
  - 多行貼上、TXT/CSV 檔案匯入、**序號/流水號自動填入**（自動識別尾端數字遞增補零並記憶上次設定）。
  - 批次逐筆預覽切換，並支援同時匯出 **`PDF`**（支援標籤印表機單頁、獨立檔案、A4 縱向/橫向自動多格排版、自訂紙張、裁切線與裁切標記）、**`PNG`**、**`SVG`** 及 **`XLSX`（Excel 清單內嵌條碼圖片）**。

### 4. 本地增強與系統匣（System Tray）
- **一鍵複製圖片至剪貼簿**：直接將高畫質條碼圖片（含透明 PNG 圖層與標準點陣圖）複製到 Windows 剪貼簿，可直接 `Ctrl+V` 貼至 Word、Excel、PowerPoint、LINE 或 Teams。
- **縮小至系統匣常駐**：點擊右上角關閉 `(X)` 或「收入系統匣」按鈕即可常駐於右下角系統匣；雙擊圖示喚醒，右鍵選單提供快速切換產生器、**將剪貼簿文字直接轉為 QR Code** 以及「結束程式」。
- **單一實例保護**：程式已縮小在系統匣時若再次點擊執行檔，會自動喚醒既有視窗而不重複啟動。

## 下載與執行

### 方式一：直接下載執行檔（推薦）
前往本專案的 **[GitHub Releases](https://github.com/eton7946/BarcodeGenerator/releases/latest)** 頁面下載：
- **`BarcodeOceanLocal.exe`（免安裝獨立版）**：內建完整執行環境，任何 Windows 10 / 11（64 位元）電腦下載後**直接雙擊即可執行**，無須額外安裝 .NET Runtime。
- **`BarcodeOceanLocal-light.exe`（輕量版）**：體積較小（約 20 MB），適用於電腦已安裝 .NET 9 Desktop Runtime 的環境。

### 方式二：從原始碼自行編譯
```powershell
# 免安裝獨立單一執行檔 (Self-Contained)
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\publish\standalone

# 輕量單一執行檔 (需已安裝 .NET 9 Desktop Runtime)
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
```
