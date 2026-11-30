# QElectroTech 台灣繁體中文化專案 (zh_TW)

本專案針對本機安裝之 **QElectroTech V 0.100.0**（同時相容後續新版 `master`）完成完整台灣繁體中文化（台灣電機／自動控制／氣壓油壓工程慣用術語）。

## 完成範圍

1. **主程式介面語系檔（`lang/`）**
   - `qet_zh_TW.qm` 與 `qet_zh.qm`：共 **8,429 條**翻譯（完整涵蓋新版 6,492 條英文鍵值與 0.100.0 舊版 1,937 條法文／英文鍵值，補齊全部 949 處未譯字串，並將大陸用語校訂為台灣電機與軟體慣用詞）。
   - 隨附 Qt 5 繁體中文底層對話方塊語系檔（`qt_zh_TW.qm` / `qt_zh.qm` 等），確保「開啟／儲存／列印／取消」等系統對話方塊亦為繁體中文。
2. **官方元件庫全面繁體中文化（`elements/`）**
   - **1,134 個**分類目錄（`qet_directory`）100% 補齊 `<name lang="zh">` 與 `<name lang="zh_TW">`。
   - **8,597 個**元件符號（`*.elmt`）100% 補齊繁體中文名稱（同時保留原廠型號如 `6ES7`、`LC1D`、`035500` 等方便檢索）。
3. **圖框範本修正與中文化（`titleblocks/`）**
   - 修正全部 **10 個** `.titleblock` 圖框範本標籤（例如將原本誤譯為「职称」的 `Title` 修正為「圖名」，並補齊 `繪圖者`、`日期`、`檔案`、`圖頁` 等繁體中文標籤）。

---

## 使用方式（二選一）

### 方式 A：免管理員權限直接啟動（立即可用）
直接雙擊執行本資料夾內的：
- **`Launch_QET_zh_TW.bat`**

此啟動器會自動載入本資料夾下的 `lang/`、`elements/` 與 `titleblocks/`，無須修改 `C:\Program Files\QElectroTech`。

### 方式 B：一鍵永久安裝至系統目錄（推薦）
若希望直接從 Windows「開始功能表」、原本桌面捷徑或雙擊 `.qet` 圖檔時皆預設載入完整繁體中文：
1. 請先關閉正在執行的 QElectroTech。
2. 雙擊執行本資料夾內的 **`Install_to_ProgramFiles.bat`**，並在跳出的 Windows UAC 視窗點選「**是**」授予管理員權限。
3. 安裝腳本會自動備份原始 `qet_zh.qm` 為 `qet_zh.qm.orig.bak`、同步語系檔與元件庫至 `C:\Program Files\QElectroTech`，並清除舊元件快取 `elements_cache.sqlite`（首次啟動 QElectroTech 時會自動重建繁體中文快取，約需 20 秒）。

---

## 目錄結構

- `Launch_QET_zh_TW.bat`：免系統管理員權限繁體中文啟動器
- `Install_to_ProgramFiles.bat`：一鍵寫入 `C:\Program Files\QElectroTech` 安裝腳本
- `lang/`：編譯完成之 `qet_zh_TW.qm`、`qet_zh.qm` 與 Qt 繁體中文 `.qm` 語系檔
- `elements/`：完整繁體中文化之官方元件庫（1,134 個分類 + 8,597 個元件）
- `titleblocks/`：繁體中文化之圖框範本（10 個 `.titleblock`）
- `src/`：原始 `.ts` 語系檔、詞庫 JSON 與 C# 編譯轉換工具原始碼（日後升級新版可重複執行）
