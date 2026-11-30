[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Web.Extensions
Add-Type -AssemblyName Microsoft.VisualBasic

$scratch = "$PSScriptRoot"
$projDir = "(Split-Path -Parent $PSScriptRoot)"
New-Item -ItemType Directory -Force -Path "$projDir\lang", "$projDir\src" | Out-Null

# Taiwan terminology refinement table (ordered longest-first where needed)
$twTerms = @(
    @("許可協議", "授權條款"),
    @("许可协议", "授權條款"),
    @("相關庫", "相關函式庫"),
    @("打印機", "印表機"),
    @("打印預覽", "預覽列印"),
    @("打印", "列印"),
    @("另存為", "另存新檔"),
    @("重命名", "重新命名"),
    @("文件夾", "資料夾"),
    @("剪貼板", "剪貼簿"),
    @("首選項", "偏好設定"),
    @("對話框", "對話方塊"),
    @("複選框", "核取方塊"),
    @("單選按鈕", "選項按鈕"),
    @("下拉列表", "下拉式選單"),
    @("選項卡", "分頁"),
    @("傳感器", "感測器"),
    @("二極管", "二極體"),
    @("三極管", "電晶體"),
    @("晶體管", "電晶體"),
    @("可編程", "可程式"),
    @("母線", "匯流排"),
    @("默認", "預設"),
    @("保存", "儲存"),
    @("打開", "開啟"),
    @("撤銷", "復原"),
    @("剪切", "剪下"),
    @("粘貼", "貼上"),
    @("黏貼", "貼上"),
    @("查找", "尋找"),
    @("菜單", "選單"),
    @("鼠標", "滑鼠"),
    @("光標", "游標"),
    @("激活", "啟用"),
    @("字體", "字型"),
    @("信息", "資訊"),
    @("軟件", "軟體"),
    @("硬件", "硬體"),
    @("網絡", "網路"),
    @("鏈接", "連結"),
    @("刷新", "重新整理"),
    @("全屏", "全螢幕"),
    @("日誌", "紀錄"),
    @("字段", "欄位"),
    @("宏", "巨集")
)

function ConvertTo-TaiwanZh([string]$text, [bool]$fromSimplified) {
    if ([string]::IsNullOrEmpty($text)) { return $text }
    $res = $text
    if ($fromSimplified) {
        $res = [Microsoft.VisualBasic.Strings]::StrConv($res, [Microsoft.VisualBasic.VbStrConv]::TraditionalChinese, 1028)
    }
    foreach ($pair in $twTerms) {
        if ($res.Contains($pair[0])) {
            # Avoid turning standalone 宏 inside words if any, though in QET 宏 only means Macro
            $res = $res.Replace($pair[0], $pair[1])
        }
    }
    return $res
}

# Load JavaScriptSerializer with custom Dictionary reading to preserve case-sensitive keys ("Top" vs "top")
$jsonText = [System.IO.File]::ReadAllText("$scratch\ui_missing_zh_TW.json", [System.Text.Encoding]::UTF8)
# Parse JSON preserving exact case-sensitive keys using regex over well-formed string:string JSON object
$uiMissing = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
$js = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$js.MaxJsonLength = 67108864
# JavaScriptSerializer uses Dictionary<string, object> with Ordinal key comparison!
$rawDict = $js.DeserializeObject($jsonText)
foreach ($kv in $rawDict.GetEnumerator()) {
    $uiMissing[$kv.Key] = [string]$kv.Value
}
Write-Output "Loaded ui_missing_zh_TW.json entries: $($uiMissing.Count)"

# 1. Load and polish master qet_zh_TW.ts
$twDoc = New-Object System.Xml.XmlDocument
$twDoc.PreserveWhitespace = $true
$twDoc.Load("$scratch\qet_zh_TW.ts")

$masterByKey = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
$masterBySrc = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
$masterBySrcCI = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::OrdinalIgnoreCase)

# Final QM message map: Key = "ctx`0src`0cmt" -> Value = zh_TW translation
$qmMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)

$filledCount = 0
$polishedCount = 0

foreach ($ctx in $twDoc.SelectNodes("//context")) {
    $cName = $ctx.SelectSingleNode("name").InnerText
    foreach ($msg in $ctx.SelectNodes("message")) {
        $src = $msg.SelectSingleNode("source").InnerText
        $cmtNode = $msg.SelectSingleNode("comment")
        $cmt = if ($cmtNode) { $cmtNode.InnerText } else { "" }
        $trElem = [System.Xml.XmlElement]$msg.SelectSingleNode("translation")
        if (-not $trElem) { continue }
        $tType = $trElem.GetAttribute("type")

        $nfList = $trElem.SelectNodes("numerusform")
        $curTr = ""
        if ($nfList.Count -gt 0) {
            $curTr = $nfList[0].InnerText
        } else {
            $curTr = $trElem.InnerText
        }

        if ([string]::IsNullOrWhiteSpace($curTr)) {
            if ($uiMissing.ContainsKey($src)) {
                $curTr = $uiMissing[$src]
                $filledCount++
            }
        } else {
            $polished = ConvertTo-TaiwanZh $curTr $false
            if ($polished -cne $curTr) {
                $curTr = $polished
                $polishedCount++
            }
        }

        if (-not [string]::IsNullOrWhiteSpace($curTr)) {
            if ($nfList.Count -gt 0) {
                foreach ($nf in $nfList) { $nf.InnerText = $curTr }
            } else {
                $trElem.InnerText = $curTr
            }
            if ($tType -eq "unfinished") {
                $trElem.RemoveAttribute("type")
            }

            $k = "$cName`0$src`0$cmt"
            $qmMap[$k] = $curTr
            $masterByKey[$k] = $curTr
            if (-not $masterBySrc.ContainsKey($src)) { $masterBySrc[$src] = $curTr }
            if (-not $masterBySrcCI.ContainsKey($src)) { $masterBySrcCI[$src] = $curTr }
        }
    }
}

# Save polished qet_zh_TW.ts
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$sw = New-Object System.IO.StreamWriter("$projDir\src\qet_zh_TW.ts", $false, $utf8NoBom)
$twDoc.Save($sw)
$sw.Close()
Write-Output "Saved polished qet_zh_TW.ts (filled=$filledCount, polished=$polishedCount, qmMap=$($qmMap.Count))"

# 2. Load 0.100 qet_zh_0100.ts and qet_en_0100.ts to add ALL 0.100 French/legacy source keys!
$zh0100Doc = New-Object System.Xml.XmlDocument
$zh0100Doc.PreserveWhitespace = $true
$zh0100Doc.Load("$scratch\qet_zh_0100.ts")
$zh0100Map = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
foreach ($ctx in $zh0100Doc.SelectNodes("//context")) {
    $cName = $ctx.SelectSingleNode("name").InnerText
    foreach ($msg in $ctx.SelectNodes("message")) {
        $src = $msg.SelectSingleNode("source").InnerText
        $cmtNode = $msg.SelectSingleNode("comment")
        $cmt = if ($cmtNode) { $cmtNode.InnerText } else { "" }
        $trNode = $msg.SelectSingleNode("translation")
        if (-not $trNode) { continue }
        $nf = $trNode.SelectSingleNode("numerusform")
        $tr = if ($nf) { $nf.InnerText } else { $trNode.InnerText }
        if (-not [string]::IsNullOrWhiteSpace($tr)) {
            $zh0100Map["$cName`0$src`0$cmt"] = ConvertTo-TaiwanZh $tr $true
        }
    }
}

# Extra fallback translations for the handful of 0.100 strings missing in both master and qet_zh_0100
$extra0100 = @{
    "Apply to Selected Folios" = "套用至所選圖頁"
    "<Shift> to move" = "<Shift> 移動"
    "`n<Shift> to move" = "`n<Shift> 移動"
    "Folio Autonumbering" = "圖頁自動編號"
    "Folio Auto Numbering" = "圖頁自動編號"
    "Folio Auto Numbering :" = "圖頁自動編號："
    "x 1" = "x 1"
    "x 2" = "x 2"
    "x 3" = "x 3"
}

$en0100Doc = New-Object System.Xml.XmlDocument
$en0100Doc.PreserveWhitespace = $true
$en0100Doc.Load("$scratch\qet_en_0100.ts")

$added0100 = 0
$stillMissing0100 = 0
foreach ($ctx in $en0100Doc.SelectNodes("//context")) {
    $cName = $ctx.SelectSingleNode("name").InnerText
    foreach ($msg in $ctx.SelectNodes("message")) {
        $src0100 = $msg.SelectSingleNode("source").InnerText
        $cmtNode = $msg.SelectSingleNode("comment")
        $cmt = if ($cmtNode) { $cmtNode.InnerText } else { "" }
        $k0100 = "$cName`0$src0100`0$cmt"
        if ($qmMap.ContainsKey($k0100)) { continue }

        $trNode = $msg.SelectSingleNode("translation")
        $nf = $trNode.SelectSingleNode("numerusform")
        $enStr = if ($nf) { $nf.InnerText } else { $trNode.InnerText }
        if ([string]::IsNullOrWhiteSpace($enStr)) { $enStr = $src0100 }
        $enSheet = $enStr -replace 'Folios','Sheets' -replace 'folios','sheets' -replace 'Folio','Sheet' -replace 'folio','sheet'

        $zhTw = $null
        if ($masterByKey.ContainsKey("$cName`0$enStr`0$cmt")) { $zhTw = $masterByKey["$cName`0$enStr`0$cmt"] }
        elseif ($masterByKey.ContainsKey("$cName`0$enSheet`0$cmt")) { $zhTw = $masterByKey["$cName`0$enSheet`0$cmt"] }
        elseif ($masterBySrc.ContainsKey($enStr)) { $zhTw = $masterBySrc[$enStr] }
        elseif ($masterBySrc.ContainsKey($enSheet)) { $zhTw = $masterBySrc[$enSheet] }
        elseif ($masterBySrcCI.ContainsKey($enStr.Trim())) { $zhTw = $masterBySrcCI[$enStr.Trim()] }
        elseif ($masterBySrcCI.ContainsKey($enSheet.Trim())) { $zhTw = $masterBySrcCI[$enSheet.Trim()] }
        elseif ($zh0100Map.ContainsKey($k0100)) { $zhTw = $zh0100Map[$k0100] }
        elseif ($extra0100.ContainsKey($enStr)) { $zhTw = $extra0100[$enStr] }

        if ($zhTw) {
            $qmMap[$k0100] = $zhTw
            $added0100++
        } else {
            $stillMissing0100++
        }
    }
}
# Also add any remaining keys directly from zh0100Map
foreach ($kv in $zh0100Map.GetEnumerator()) {
    if (-not $qmMap.ContainsKey($kv.Key)) {
        $qmMap[$kv.Key] = $kv.Value
        $added0100++
    }
}
Write-Output "Added 0.100 legacy keys: $added0100 (unmatched residual: $stillMissing0100). Total QM entries: $($qmMap.Count)"

# 3. Compile Qt .qm binary (qet_zh_TW.qm & qet_zh.qm)
function Write-BeInt32([System.IO.Stream]$s, [uint32]$v) {
    $s.WriteByte([byte](($v -shr 24) -band 0xFF))
    $s.WriteByte([byte](($v -shr 16) -band 0xFF))
    $s.WriteByte([byte](($v -shr 8) -band 0xFF))
    $s.WriteByte([byte]($v -band 0xFF))
}

function Get-QtElfHash([byte[]]$srcB, [byte[]]$cmtB) {
    [uint32]$h = 0
    for ($i = 0; $i -lt $srcB.Length; $i++) {
        $h = [uint32](($h -shl 4) + [uint32]$srcB[$i])
        [uint32]$g = $h -band 0xF0000000
        if ($g -ne 0) { $h = $h -bxor ($g -shr 24) }
        $h = $h -band (-bnot $g)
    }
    for ($i = 0; $i -lt $cmtB.Length; $i++) {
        $h = [uint32](($h -shl 4) + [uint32]$cmtB[$i])
        [uint32]$g = $h -band 0xF0000000
        if ($g -ne 0) { $h = $h -bxor ($g -shr 24) }
        $h = $h -band (-bnot $g)
    }
    if ($h -eq 0) { return [uint32]1 }
    return $h
}

$msgStream = New-Object System.IO.MemoryStream(524288)
# Store ([uint64]$hashShiftedOrOffset) for ultra-fast native array sort!
$hashPairs = New-Object 'System.Collections.Generic.List[uint64]' ($qmMap.Count)
$utf8 = [System.Text.Encoding]::UTF8
$utf16be = [System.Text.Encoding]::BigEndianUnicode

foreach ($kv in $qmMap.GetEnumerator()) {
    $parts = $kv.Key.Split([char]0)
    $ctxStr = $parts[0]
    $srcStr = $parts[1]
    $cmtStr = if ($parts.Length -gt 2) { $parts[2] } else { "" }
    $trStr  = $kv.Value
    if ([string]::IsNullOrEmpty($trStr)) { continue }

    $srcB = $utf8.GetBytes($srcStr)
    $cmtB = $utf8.GetBytes($cmtStr)
    $ctxB = $utf8.GetBytes($ctxStr)
    $trB  = $utf16be.GetBytes($trStr)

    [uint32]$offset = [uint32]$msgStream.Position
    [uint32]$elf = Get-QtElfHash $srcB $cmtB
    [uint64]$packed = (([uint64]$elf) -shl 32) -bor ([uint64]$offset)
    $hashPairs.Add($packed)

    # Tag 0x03 Translation (UTF-16BE)
    $msgStream.WriteByte(0x03)
    Write-BeInt32 $msgStream ([uint32]$trB.Length)
    $msgStream.Write($trB, 0, $trB.Length)

    # Tag 0x08 Comment (UTF-8)
    $msgStream.WriteByte(0x08)
    Write-BeInt32 $msgStream ([uint32]$cmtB.Length)
    if ($cmtB.Length -gt 0) { $msgStream.Write($cmtB, 0, $cmtB.Length) }

    # Tag 0x06 SourceText (UTF-8)
    $msgStream.WriteByte(0x06)
    Write-BeInt32 $msgStream ([uint32]$srcB.Length)
    if ($srcB.Length -gt 0) { $msgStream.Write($srcB, 0, $srcB.Length) }

    # Tag 0x07 Context (UTF-8)
    if ($ctxB.Length -gt 0) {
        $msgStream.WriteByte(0x07)
        Write-BeInt32 $msgStream ([uint32]$ctxB.Length)
        $msgStream.Write($ctxB, 0, $ctxB.Length)
    }

    # Tag 0x01 End
    $msgStream.WriteByte(0x01)
}

$hashPairs.Sort()
$msgBytes = $msgStream.ToArray()

function Save-QmFile([string]$outPath, [string]$langCode) {
    $fs = New-Object System.IO.FileStream($outPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    $magic = [byte[]]@(0x3C,0xB8,0x64,0x18,0xCA,0xEF,0x9C,0x95,0xCD,0x21,0x1C,0xBF,0x60,0xA1,0xBD,0xDD)
    $fs.Write($magic, 0, 16)

    # Section 0xA7 Language
    $langB = [System.Text.Encoding]::ASCII.GetBytes($langCode)
    $fs.WriteByte(0xA7)
    Write-BeInt32 $fs ([uint32]$langB.Length)
    $fs.Write($langB, 0, $langB.Length)

    # Section 0x42 Hashes
    $fs.WriteByte(0x42)
    Write-BeInt32 $fs ([uint32]($hashPairs.Count * 8))
    foreach ($p in $hashPairs) {
        [uint32]$h = [uint32](($p -shr 32) -band 0xFFFFFFFF)
        [uint32]$o = [uint32]($p -band 0xFFFFFFFF)
        Write-BeInt32 $fs $h
        Write-BeInt32 $fs $o
    }

    # Section 0x69 Messages
    $fs.WriteByte(0x69)
    Write-BeInt32 $fs ([uint32]$msgBytes.Length)
    $fs.Write($msgBytes, 0, $msgBytes.Length)
    $fs.Close()
}

Save-QmFile "$projDir\lang\qet_zh_TW.qm" "zh_TW"
Save-QmFile "$projDir\lang\qet_zh.qm" "zh_TW"

# Copy Qt base zh_TW translations and create _zh aliases + qet_en.qm fallback
$sysLangDir = "C:\Program Files\QElectroTech\lang"
foreach ($base in @("qt", "qt_help", "assistant", "designer", "linguist")) {
    $srcTw = "$sysLangDir\${base}_zh_TW.qm"
    if (Test-Path $srcTw) {
        Copy-Item $srcTw "$projDir\lang\${base}_zh_TW.qm" -Force
        Copy-Item $srcTw "$projDir\lang\${base}_zh.qm" -Force
    }
}
Copy-Item "$sysLangDir\qet_en.qm" "$projDir\lang\qet_en.qm" -Force

Get-ChildItem "$projDir\lang" | Select-Object Name, Length

