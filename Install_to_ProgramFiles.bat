@echo off
chcp 65001 >nul
setlocal

:: Check for Administrator privileges; self-elevate via UAC if needed
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo 正在請求系統管理員權限以寫入 C:\Program Files\QElectroTech ...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

set "SRC_ROOT=%~dp0"
if "%SRC_ROOT:~-1%"=="\" set "SRC_ROOT=%SRC_ROOT:~0,-1%"
set "DST_ROOT=C:\Program Files\QElectroTech"
set "QET_DATA=%APPDATA%\QElectroTech\QElectroTech"

echo ============================================================
echo   QElectroTech 0.100.0 台灣繁體中文化一鍵安裝程式
echo   (主程式介面 + 9,731 個元件庫與分類 + 圖框範本)
echo ============================================================
echo.

tasklist /FI "IMAGENAME eq qelectrotech.exe" 2>nul | find /I "qelectrotech.exe" >nul
if %errorlevel% equ 0 (
    echo [提醒] 偵測到 QElectroTech 正在執行中，請先關閉 QElectroTech 視窗後按任意鍵繼續...
    pause
)

echo [1/4] 備份原始語系檔並複製繁體中文 .qm 語系檔...
if exist "%DST_ROOT%\lang\qet_zh.qm" (
    if not exist "%DST_ROOT%\lang\qet_zh.qm.orig.bak" (
        copy /y "%DST_ROOT%\lang\qet_zh.qm" "%DST_ROOT%\lang\qet_zh.qm.orig.bak" >nul
    )
)
copy /y "%SRC_ROOT%\lang\qet_zh_TW.qm" "%DST_ROOT%\lang\qet_zh_TW.qm" >nul
copy /y "%SRC_ROOT%\lang\qet_zh.qm" "%DST_ROOT%\lang\qet_zh.qm" >nul
for %%B in (qt qt_help assistant designer linguist) do (
    if exist "%SRC_ROOT%\lang\%%B_zh.qm" copy /y "%SRC_ROOT%\lang\%%B_zh.qm" "%DST_ROOT%\lang\%%B_zh.qm" >nul
)

echo [2/4] 同步繁體中文元件庫 (1,134 個分類 + 8,597 個元件，使用多執行緒加速)...
robocopy "%SRC_ROOT%\elements" "%DST_ROOT%\elements" /E /MT:8 /NFL /NDL /NJH /NJS /R:1 /W:1 >nul

echo [3/4] 同步繁體中文圖框範本 (Titleblocks)...
robocopy "%SRC_ROOT%\titleblocks" "%DST_ROOT%\titleblocks" /E /NFL /NDL /NJH /NJS /R:1 /W:1 >nul

echo [4/4] 清除元件快取資料庫以重新載入繁體中文名稱...
reg add "HKCU\Software\QElectroTech\QElectroTech\elements-collections" /v "common-collection-path" /t REG_SZ /d "default" /f >nul 2>&1
if exist "%QET_DATA%\elements_cache.sqlite" del /f /q "%QET_DATA%\elements_cache.sqlite"

echo.
echo [完成！] QElectroTech 已完整套用台灣繁體中文介面與元件庫！
echo 現在您可以直接從開始功能表或桌面捷徑開啟 QElectroTech（首次開啟將自動重建中文元件快取，約需 20 秒）。
echo.
pause
