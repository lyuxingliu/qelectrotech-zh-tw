using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public class ElementLocalizer {
    static readonly Regex NamesBlockRx = new Regex(@"(<names[^>]*>)([\s\S]*?)(</names>)", RegexOptions.None);
    static readonly Regex NameTagRx = new Regex(@"<name\s+lang=""([^""]+)""\s*>([\s\S]*?)</name>", RegexOptions.None);
    static readonly Regex ExistingZhRx = new Regex(@"\s*<name\s+lang=""(zh|zh_TW)""\s*>[\s\S]*?</name>", RegexOptions.None);

    static readonly Regex TbLabelBlockRx = new Regex(@"(<label[^>]*>)([\s\S]*?)(</label>)", RegexOptions.None);
    static readonly Regex TbTransTagRx = new Regex(@"<translation\s+lang=""([^""]+)""\s*>([\s\S]*?)</translation>", RegexOptions.None);
    static readonly Regex TbExistingZhRx = new Regex(@"\s*<translation\s+lang=""(zh|zh_TW)""\s*>[\s\S]*?</translation>", RegexOptions.None);

    class PhraseRule {
        public Regex Rx;
        public string Replacement;
    }

    public static void Run(string scratchDir, string srcElemRoot, string dstElemRoot, string srcTbRoot, string dstTbRoot) {
        Console.OutputEncoding = Encoding.UTF8;
        var js = new JavaScriptSerializer();
        js.MaxJsonLength = 67108864;

        // 1. Load dir_zh_TW.json
        var dirDict = new Dictionary<string, string>(StringComparer.Ordinal);
        var dirDictCI = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var rawDir = js.DeserializeObject(File.ReadAllText(Path.Combine(scratchDir, "dir_zh_TW.json"), Encoding.UTF8)) as IDictionary<string, object>;
        foreach (var kv in rawDir) {
            string v = Convert.ToString(kv.Value);
            dirDict[kv.Key] = v;
            if (!dirDictCI.ContainsKey(kv.Key)) dirDictCI[kv.Key] = v;
        }

        // 2. Load elmt_lexicon_zh_TW.json
        var exactDict = new Dictionary<string, string>(StringComparer.Ordinal);
        var exactDictCI = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var phraseList = new List<KeyValuePair<string, string>>();

        var rawLex = js.DeserializeObject(File.ReadAllText(Path.Combine(scratchDir, "elmt_lexicon_zh_TW.json"), Encoding.UTF8)) as IDictionary<string, object>;
        var rawExact = rawLex["exact"] as IDictionary<string, object>;
        foreach (var kv in rawExact) {
            string v = Convert.ToString(kv.Value);
            exactDict[kv.Key] = v;
            if (!exactDictCI.ContainsKey(kv.Key)) exactDictCI[kv.Key] = v;
        }
        var rawPhrases = rawLex["phrases"] as IDictionary<string, object>;
        if (rawPhrases != null) {
            foreach (var kv in rawPhrases) {
                phraseList.Add(new KeyValuePair<string, string>(kv.Key, Convert.ToString(kv.Value)));
            }
        } else {
            var arrPhrases = rawLex["phrases"] as System.Collections.IEnumerable;
            if (arrPhrases != null) {
                foreach (object item in arrPhrases) {
                    var d = item as IDictionary<string, object>;
                    if (d != null && d.ContainsKey("src") && d.ContainsKey("dst")) {
                        phraseList.Add(new KeyValuePair<string, string>(Convert.ToString(d["src"]), Convert.ToString(d["dst"])));
                    }
                }
            }
        }
        phraseList.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));

        var rules = new List<PhraseRule>(phraseList.Count);
        foreach (var kv in phraseList) {
            if (string.IsNullOrEmpty(kv.Key)) continue;
            string esc = Regex.Escape(kv.Key);
            string pat = @"(?<![A-Za-z0-9\u00C0-\u017F])" + esc + @"(?![A-Za-z0-9\u00C0-\u017F])";
            rules.Add(new PhraseRule {
                Rx = new Regex(pat, RegexOptions.IgnoreCase),
                Replacement = kv.Value
            });
        }

        Console.WriteLine(string.Format("Loaded {0} dir entries, {1} exact elmt entries, {2} phrase rules.",
            dirDict.Count, exactDict.Count, rules.Count));

        var elmtMemo = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        Func<string, string> translateElmt = (string src) => {
            return elmtMemo.GetOrAdd(src, (string s) => {
                string v;
                if (exactDict.TryGetValue(s, out v)) return v;
                if (exactDictCI.TryGetValue(s, out v)) return v;
                if (dirDict.TryGetValue(s, out v)) return v;
                if (dirDictCI.TryGetValue(s, out v)) return v;
                string res = s;
                for (int i = 0; i < rules.Count; i++) {
                    res = rules[i].Rx.Replace(res, rules[i].Replacement);
                }
                // Add space cleanups if needed
                return res;
            });
        };

        Func<string, string> translateDir = (string src) => {
            string v;
            if (dirDict.TryGetValue(src, out v)) return v;
            if (dirDictCI.TryGetValue(src, out v)) return v;
            return translateElmt(src);
        };

        var utf8NoBom = new UTF8Encoding(false);

        // 3. Process all files in srcElemRoot -> dstElemRoot
        var allElemFiles = Directory.GetFiles(srcElemRoot, "*", SearchOption.AllDirectories);
        int dirUpdated = 0, elmtUpdated = 0, otherCopied = 0;

        // Pre-create all directories
        foreach (string dir in Directory.GetDirectories(srcElemRoot, "*", SearchOption.AllDirectories)) {
            string rel = dir.Substring(srcElemRoot.Length).TrimStart('\\', '/');
            Directory.CreateDirectory(Path.Combine(dstElemRoot, rel));
        }
        Directory.CreateDirectory(dstElemRoot);

        Parallel.ForEach(allElemFiles, (string srcFile) => {
            string rel = srcFile.Substring(srcElemRoot.Length).TrimStart('\\', '/');
            string dstFile = Path.Combine(dstElemRoot, rel);
            string fileName = Path.GetFileName(srcFile);

            if (string.Equals(fileName, "qet_directory", StringComparison.OrdinalIgnoreCase) ||
                srcFile.EndsWith(".elmt", StringComparison.OrdinalIgnoreCase)) {
                bool isDir = string.Equals(fileName, "qet_directory", StringComparison.OrdinalIgnoreCase);
                string xml = File.ReadAllText(srcFile, Encoding.UTF8);
                Match m = NamesBlockRx.Match(xml);
                if (m.Success) {
                    string inner = m.Groups[2].Value;
                    string en = null, fr = null, firstAny = null;
                    foreach (Match nm in NameTagRx.Matches(inner)) {
                        string lang = nm.Groups[1].Value;
                        string val = System.Net.WebUtility.HtmlDecode(nm.Groups[2].Value).Trim();
                        if (firstAny == null && val.Length > 0) firstAny = val;
                        if (lang == "en" && val.Length > 0) en = val;
                        else if (lang == "fr" && val.Length > 0) fr = val;
                    }
                    string pick = en != null ? en : (fr != null ? fr : firstAny);
                    if (!string.IsNullOrEmpty(pick)) {
                        string zhTw = isDir ? translateDir(pick) : translateElmt(pick);
                        if (!string.IsNullOrEmpty(zhTw)) {
                            string cleanedInner = ExistingZhRx.Replace(inner, "");
                            string escZh = SecurityElement.Escape(zhTw);
                            string newBlock = m.Groups[1].Value + cleanedInner.TrimEnd()
                                + "\n        <name lang=\"zh\">" + escZh + "</name>"
                                + "\n        <name lang=\"zh_TW\">" + escZh + "</name>\n    "
                                + m.Groups[3].Value;
                            xml = xml.Substring(0, m.Index) + newBlock + xml.Substring(m.Index + m.Length);
                            if (isDir) Interlocked.Increment(ref dirUpdated);
                            else Interlocked.Increment(ref elmtUpdated);
                        }
                    }
                }
                File.WriteAllText(dstFile, xml, utf8NoBom);
            } else {
                File.Copy(srcFile, dstFile, true);
                Interlocked.Increment(ref otherCopied);
            }
        });

        Console.WriteLine(string.Format("Elements localized -> qet_directory: {0}, .elmt: {1}, other copied: {2}",
            dirUpdated, elmtUpdated, otherCopied));

        // 4. Localize Titleblocks!
        var tbDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Author", "繪圖者" },
            { "Author:", "繪圖者：" },
            { "Date", "日期" },
            { "Date:", "日期：" },
            { "Title", "圖名" },
            { "Title:", "圖名：" },
            { "File", "檔案" },
            { "File:", "檔案：" },
            { "Folio", "圖頁" },
            { "Folio:", "圖頁：" },
            { "Sheet", "圖頁" },
            { "Plant", "廠區" },
            { "Location", "位置" },
            { "Scale", "比例" },
            { "Rev", "版次" },
            { "Rev.", "版次" },
            { "Revision", "版次" },
            { "Index", "版次" },
            { "Page", "頁次" },
            { "Drawn by", "繪製" },
            { "Checked by", "審核" },
            { "Approved by", "核准" },
            { "Modified", "修改" },
            { "Project", "專案" },
            { "Document", "文件" },
            { "Number", "編號" },
            { "Format", "圖幅" }
        };

        Directory.CreateDirectory(dstTbRoot);
        int tbUpdated = 0;
        foreach (string tbFile in Directory.GetFiles(srcTbRoot, "*.titleblock", SearchOption.TopDirectoryOnly)) {
            string xml = File.ReadAllText(tbFile, Encoding.UTF8);
            string newXml = TbLabelBlockRx.Replace(xml, (Match m) => {
                string inner = m.Groups[2].Value;
                string en = null, fr = null;
                foreach (Match tm in TbTransTagRx.Matches(inner)) {
                    string lang = tm.Groups[1].Value;
                    string val = System.Net.WebUtility.HtmlDecode(tm.Groups[2].Value).Trim();
                    if (lang == "en" && val.Length > 0) en = val;
                    else if (lang == "fr" && val.Length > 0) fr = val;
                }
                string pick = en != null ? en : fr;
                if (string.IsNullOrEmpty(pick)) return m.Value;
                string zhTw;
                if (!tbDict.TryGetValue(pick, out zhTw)) {
                    zhTw = translateElmt(pick);
                }
                string cleaned = TbExistingZhRx.Replace(inner, "");
                string escZh = SecurityElement.Escape(zhTw);
                return m.Groups[1].Value + cleaned.TrimEnd()
                    + "\n                <translation lang=\"zh\">" + escZh + "</translation>"
                    + "\n                <translation lang=\"zh_TW\">" + escZh + "</translation>\n            "
                    + m.Groups[3].Value;
            });
            string dstTb = Path.Combine(dstTbRoot, Path.GetFileName(tbFile));
            File.WriteAllText(dstTb, newXml, utf8NoBom);
            tbUpdated++;
        }
        Console.WriteLine("Titleblocks localized: " + tbUpdated);
    }
}
