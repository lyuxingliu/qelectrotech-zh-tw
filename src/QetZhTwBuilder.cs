using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security;
using System.Xml;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.VisualBasic;

public class QetZhTwBuilder {
    static readonly string[][] TwTerms = new string[][] {
        new string[] { "許可協議", "授權條款" },
        new string[] { "许可协议", "授權條款" },
        new string[] { "相關庫", "相關函式庫" },
        new string[] { "打印機", "印表機" },
        new string[] { "打印預覽", "預覽列印" },
        new string[] { "打印", "列印" },
        new string[] { "另存為", "另存新檔" },
        new string[] { "重命名", "重新命名" },
        new string[] { "文件夾", "資料夾" },
        new string[] { "剪貼板", "剪貼簿" },
        new string[] { "首選項", "偏好設定" },
        new string[] { "對話框", "對話方塊" },
        new string[] { "複選框", "核取方塊" },
        new string[] { "單選按鈕", "選項按鈕" },
        new string[] { "下拉列表", "下拉式選單" },
        new string[] { "選項卡", "分頁" },
        new string[] { "傳感器", "感測器" },
        new string[] { "二極管", "二極體" },
        new string[] { "三極管", "電晶體" },
        new string[] { "晶體管", "電晶體" },
        new string[] { "可編程", "可程式" },
        new string[] { "母線", "匯流排" },
        new string[] { "默認", "預設" },
        new string[] { "保存", "儲存" },
        new string[] { "打開", "開啟" },
        new string[] { "撤銷", "復原" },
        new string[] { "剪切", "剪下" },
        new string[] { "粘貼", "貼上" },
        new string[] { "黏貼", "貼上" },
        new string[] { "查找", "尋找" },
        new string[] { "菜單", "選單" },
        new string[] { "鼠標", "滑鼠" },
        new string[] { "光標", "游標" },
        new string[] { "激活", "啟用" },
        new string[] { "字體", "字型" },
        new string[] { "信息", "資訊" },
        new string[] { "軟件", "軟體" },
        new string[] { "硬件", "硬體" },
        new string[] { "網絡", "網路" },
        new string[] { "鏈接", "連結" },
        new string[] { "刷新", "重新整理" },
        new string[] { "全屏", "全螢幕" },
        new string[] { "日誌", "紀錄" },
        new string[] { "字段", "欄位" },
        new string[] { "宏", "巨集" }
    };

    static string ConvertToTw(string text, bool fromSimplified) {
        if (string.IsNullOrEmpty(text)) return text;
        string res = fromSimplified ? Strings.StrConv(text, VbStrConv.TraditionalChinese, 1028) : text;
        for (int i = 0; i < TwTerms.Length; i++) {
            if (res.IndexOf(TwTerms[i][0], StringComparison.Ordinal) >= 0) {
                res = res.Replace(TwTerms[i][0], TwTerms[i][1]);
            }
        }
        return res;
    }

    static uint ElfHash(byte[] srcB, byte[] cmtB) {
        unchecked {
            uint h = 0;
            for (int i = 0; i < srcB.Length; i++) {
                h = (h << 4) + srcB[i];
                uint g = h & 0xf0000000u;
                if (g != 0) h ^= g >> 24;
                h &= ~g;
            }
            for (int i = 0; i < cmtB.Length; i++) {
                h = (h << 4) + cmtB[i];
                uint g = h & 0xf0000000u;
                if (g != 0) h ^= g >> 24;
                h &= ~g;
            }
            return h != 0 ? h : 1u;
        }
    }

    static void WriteBeU32(Stream s, uint v) {
        s.WriteByte((byte)((v >> 24) & 0xFFu));
        s.WriteByte((byte)((v >> 16) & 0xFFu));
        s.WriteByte((byte)((v >> 8) & 0xFFu));
        s.WriteByte((byte)(v & 0xFFu));
    }

    static uint ReadBeU32(byte[] b, int o) {
        return ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | (uint)b[o + 3];
    }

    public static void BuildQm(string scratchDir, string projDir, string sysLangDir) {
        Console.OutputEncoding = Encoding.UTF8;
        var twDoc = new XmlDocument();
        twDoc.PreserveWhitespace = true;
        twDoc.Load(Path.Combine(projDir, @"src\qet_zh_TW.ts"));

        var qmMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var masterByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        var masterBySrc = new Dictionary<string, string>(StringComparer.Ordinal);
        var masterBySrcCI = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (XmlNode ctx in twDoc.SelectNodes("//context")) {
            XmlNode cn = ctx.SelectSingleNode("name");
            string cName = cn != null ? cn.InnerText : "";
            foreach (XmlNode msg in ctx.SelectNodes("message")) {
                XmlNode sn = msg.SelectSingleNode("source");
                string src = sn != null ? sn.InnerText : "";
                XmlNode cmn = msg.SelectSingleNode("comment");
                string cmt = cmn != null ? cmn.InnerText : "";
                XmlNode trn = msg.SelectSingleNode("translation");
                if (trn == null) continue;
                XmlNode nf = trn.SelectSingleNode("numerusform");
                string tr = nf != null ? nf.InnerText : trn.InnerText;
                if (!string.IsNullOrWhiteSpace(tr)) {
                    string k = cName + "\0" + src + "\0" + cmt;
                    qmMap[k] = tr;
                    masterByKey[k] = tr;
                    if (!masterBySrc.ContainsKey(src)) masterBySrc[src] = tr;
                    if (!masterBySrcCI.ContainsKey(src)) masterBySrcCI[src] = tr;
                }
            }
        }

        // Load 0.100 qet_zh_0100.ts
        var zh0100Doc = new XmlDocument();
        zh0100Doc.PreserveWhitespace = true;
        zh0100Doc.Load(Path.Combine(scratchDir, "qet_zh_0100.ts"));
        var zh0100Map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (XmlNode ctx in zh0100Doc.SelectNodes("//context")) {
            XmlNode cn = ctx.SelectSingleNode("name");
            string cName = cn != null ? cn.InnerText : "";
            foreach (XmlNode msg in ctx.SelectNodes("message")) {
                XmlNode sn = msg.SelectSingleNode("source");
                string src = sn != null ? sn.InnerText : "";
                XmlNode cmn = msg.SelectSingleNode("comment");
                string cmt = cmn != null ? cmn.InnerText : "";
                XmlNode trn = msg.SelectSingleNode("translation");
                if (trn == null) continue;
                XmlNode nf = trn.SelectSingleNode("numerusform");
                string tr = nf != null ? nf.InnerText : trn.InnerText;
                if (!string.IsNullOrWhiteSpace(tr)) {
                    zh0100Map[cName + "\0" + src + "\0" + cmt] = ConvertToTw(tr, true);
                }
            }
        }

        var extra0100 = new Dictionary<string, string>(StringComparer.Ordinal) {
            { "Apply to Selected Folios", "套用至所選圖頁" },
            { "<Shift> to move", "<Shift> 移動" },
            { "\n<Shift> to move", "\n<Shift> 移動" },
            { "Folio Autonumbering", "圖頁自動編號" },
            { "Folio Auto Numbering", "圖頁自動編號" },
            { "Folio Auto Numbering :", "圖頁自動編號：" },
            { "x 1", "x 1" },
            { "x 2", "x 2" },
            { "x 3", "x 3" }
        };

        var en0100Doc = new XmlDocument();
        en0100Doc.PreserveWhitespace = true;
        en0100Doc.Load(Path.Combine(scratchDir, "qet_en_0100.ts"));
        foreach (XmlNode ctx in en0100Doc.SelectNodes("//context")) {
            XmlNode cn = ctx.SelectSingleNode("name");
            string cName = cn != null ? cn.InnerText : "";
            foreach (XmlNode msg in ctx.SelectNodes("message")) {
                XmlNode sn = msg.SelectSingleNode("source");
                string src0100 = sn != null ? sn.InnerText : "";
                XmlNode cmn = msg.SelectSingleNode("comment");
                string cmt = cmn != null ? cmn.InnerText : "";
                string k0100 = cName + "\0" + src0100 + "\0" + cmt;
                if (qmMap.ContainsKey(k0100)) continue;

                XmlNode trn = msg.SelectSingleNode("translation");
                XmlNode nf = trn != null ? trn.SelectSingleNode("numerusform") : null;
                string enStr = nf != null ? nf.InnerText : (trn != null ? trn.InnerText : "");
                if (string.IsNullOrWhiteSpace(enStr)) enStr = src0100;
                string enSheet = enStr.Replace("Folios", "Sheets").Replace("folios", "sheets").Replace("Folio", "Sheet").Replace("folio", "sheet");

                string zhTw = null;
                if (!masterByKey.TryGetValue(cName + "\0" + enStr + "\0" + cmt, out zhTw) &&
                    !masterByKey.TryGetValue(cName + "\0" + enSheet + "\0" + cmt, out zhTw) &&
                    !masterBySrc.TryGetValue(enStr, out zhTw) &&
                    !masterBySrc.TryGetValue(enSheet, out zhTw) &&
                    !masterBySrcCI.TryGetValue(enStr.Trim(), out zhTw) &&
                    !masterBySrcCI.TryGetValue(enSheet.Trim(), out zhTw) &&
                    !zh0100Map.TryGetValue(k0100, out zhTw)) {
                    extra0100.TryGetValue(enStr, out zhTw);
                }
                if (!string.IsNullOrEmpty(zhTw)) {
                    qmMap[k0100] = zhTw;
                }
            }
        }
        foreach (var kv in zh0100Map) {
            if (!qmMap.ContainsKey(kv.Key)) qmMap[kv.Key] = kv.Value;
        }

        // Write Messages stream & Hashes
        var msgStream = new MemoryStream(655360);
        var hashPairs = new List<ulong>(qmMap.Count);
        Encoding utf8 = Encoding.UTF8;
        Encoding utf16be = Encoding.BigEndianUnicode;

        foreach (var kv in qmMap) {
            string[] parts = kv.Key.Split('\0');
            string ctxStr = parts[0];
            string srcStr = parts[1];
            string cmtStr = parts.Length > 2 ? parts[2] : "";
            string trStr = kv.Value;
            if (string.IsNullOrEmpty(trStr)) continue;

            byte[] srcB = utf8.GetBytes(srcStr);
            byte[] cmtB = utf8.GetBytes(cmtStr);
            byte[] ctxB = utf8.GetBytes(ctxStr);
            byte[] trB = utf16be.GetBytes(trStr);

            uint offset = (uint)msgStream.Position;
            uint elf = ElfHash(srcB, cmtB);
            ulong packed = (((ulong)elf) << 32) | ((ulong)offset);
            hashPairs.Add(packed);

            msgStream.WriteByte(0x03);
            WriteBeU32(msgStream, (uint)trB.Length);
            msgStream.Write(trB, 0, trB.Length);

            msgStream.WriteByte(0x08);
            WriteBeU32(msgStream, (uint)cmtB.Length);
            if (cmtB.Length > 0) msgStream.Write(cmtB, 0, cmtB.Length);

            msgStream.WriteByte(0x06);
            WriteBeU32(msgStream, (uint)srcB.Length);
            if (srcB.Length > 0) msgStream.Write(srcB, 0, srcB.Length);

            if (ctxB.Length > 0) {
                msgStream.WriteByte(0x07);
                WriteBeU32(msgStream, (uint)ctxB.Length);
                msgStream.Write(ctxB, 0, ctxB.Length);
            }

            msgStream.WriteByte(0x01);
        }

        hashPairs.Sort();
        byte[] msgBytes = msgStream.ToArray();
        string outLangDir = Path.Combine(projDir, "lang");
        Directory.CreateDirectory(outLangDir);

        SaveQm(Path.Combine(outLangDir, "qet_zh_TW.qm"), "zh_TW", hashPairs, msgBytes);
        SaveQm(Path.Combine(outLangDir, "qet_zh.qm"), "zh_TW", hashPairs, msgBytes);

        // Copy Qt base zh_TW translations
        string[] qtBases = new string[] { "qt", "qt_help", "assistant", "designer", "linguist" };
        for (int i = 0; i < qtBases.Length; i++) {
            string srcTw = Path.Combine(sysLangDir, qtBases[i] + "_zh_TW.qm");
            if (File.Exists(srcTw)) {
                File.Copy(srcTw, Path.Combine(outLangDir, qtBases[i] + "_zh_TW.qm"), true);
                File.Copy(srcTw, Path.Combine(outLangDir, qtBases[i] + "_zh.qm"), true);
            }
        }
        string srcEn = Path.Combine(sysLangDir, "qet_en.qm");
        if (File.Exists(srcEn)) File.Copy(srcEn, Path.Combine(outLangDir, "qet_en.qm"), true);

        VerifyQm(Path.Combine(outLangDir, "qet_zh_TW.qm"));
    }

    static void SaveQm(string outPath, string langCode, List<ulong> hashPairs, byte[] msgBytes) {
        byte[] magic = new byte[] { 0x3C, 0xB8, 0x64, 0x18, 0xCA, 0xEF, 0x9C, 0x95, 0xCD, 0x21, 0x1C, 0xBF, 0x60, 0xA1, 0xBD, 0xDD };
        using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write)) {
            fs.Write(magic, 0, 16);

            byte[] langB = Encoding.ASCII.GetBytes(langCode);
            fs.WriteByte(0xA7);
            WriteBeU32(fs, (uint)langB.Length);
            fs.Write(langB, 0, langB.Length);

            fs.WriteByte(0x42);
            WriteBeU32(fs, (uint)(hashPairs.Count * 8));
            for (int i = 0; i < hashPairs.Count; i++) {
                ulong p = hashPairs[i];
                uint h = (uint)(p >> 32);
                uint o = (uint)(p & 0xFFFFFFFFUL);
                WriteBeU32(fs, h);
                WriteBeU32(fs, o);
            }

            fs.WriteByte(0x69);
            WriteBeU32(fs, (uint)msgBytes.Length);
            fs.Write(msgBytes, 0, msgBytes.Length);
        }
    }

    static void VerifyQm(string qmPath) {
        byte[] b = File.ReadAllBytes(qmPath);
        int pos = 16;
        int hashOff = 0, hashCount = 0, msgBase = 0;
        while (pos + 5 <= b.Length) {
            byte sec = b[pos];
            int len = (int)ReadBeU32(b, pos + 1);
            if (sec == 0x42) { hashOff = pos + 5; hashCount = len / 8; }
            if (sec == 0x69) { msgBase = pos + 5; }
            pos += 5 + len;
        }
        int ok = 0, bad = 0;
        uint prevH = 0;
        bool sorted = true;
        for (int i = 0; i < hashCount; i++) {
            uint h = ReadBeU32(b, hashOff + i * 8);
            if (h < prevH) sorted = false;
            prevH = h;
            int mOff = (int)ReadBeU32(b, hashOff + i * 8 + 4);
            int p = msgBase + mOff;
            byte[] src = new byte[0], cmt = new byte[0];
            while (p < b.Length) {
                byte tag = b[p++];
                if (tag == 1) break;
                int len = (int)ReadBeU32(b, p); p += 4;
                if (tag == 6) { src = new byte[len]; Buffer.BlockCopy(b, p, src, 0, len); }
                else if (tag == 8) { cmt = new byte[len]; Buffer.BlockCopy(b, p, cmt, 0, len); }
                p += len;
            }
            if (ElfHash(src, cmt) == h) ok++; else bad++;
        }
        Console.WriteLine(string.Format("QM VERIFIED: {0} ({1} bytes) -> {2}/{3} hashes valid, sorted={4}, mismatches={5}",
            Path.GetFileName(qmPath), b.Length, ok, hashCount, sorted, bad));
    }
}
