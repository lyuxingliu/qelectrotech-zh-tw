@echo off
chcp 65001 >nul
setlocal

set "ZH_ROOT=%~dp0"
if "%ZH_ROOT:~-1%"=="\" set "ZH_ROOT=%ZH_ROOT:~0,-1%"
set "QET_DIR=C:\Program Files\QElectroTech"
set "QET_DATA=%APPDATA%\QElectroTech\QElectroTech"
set "MARKER=%QET_DATA%\.zh_tw_cache_v1"

if not exist "%MARKER%" (
    tasklist /FI "IMAGENAME eq qelectrotech.exe" 2>nul | find /I "qelectrotech.exe" >nul
    if errorlevel 1 (
        if exist "%QET_DATA%\elements_cache.sqlite" del /f /q "%QET_DATA%\elements_cache.sqlite"
        if not exist "%QET_DATA%" mkdir "%QET_DATA%"
        echo ok > "%MARKER%"
    )
)

start "" "%QET_DIR%\bin\qelectrotech.exe" -platform windows:fontengine=freetype --common-elements-dir="%ZH_ROOT%\elements/" --common-tbt-dir="%ZH_ROOT%\titleblocks/" --lang-dir="%ZH_ROOT%\lang/" %*
