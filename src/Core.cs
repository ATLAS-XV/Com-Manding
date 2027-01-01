// What there is to choose from: the languages, the list of apps, and which version is newer.
// Never touches the internet or Windows itself, so it can be tested on its own.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ComManding
{
    /// <summary>Two languages. Each text stands in the code as "English|Greek", side by side, so that neither is forgotten.</summary>
    public static class L
    {
        public static volatile bool Greek;
        static readonly CultureInfo El = CultureInfo.GetCultureInfo("el-GR"), En = CultureInfo.InvariantCulture;
        public static CultureInfo Culture { get { return Greek ? El : En; } }
        public static string T(string both)
        {
            int i = both == null ? -1 : both.IndexOf('|');
            return i < 0 ? both : Greek ? both.Substring(i + 1) : both.Substring(0, i);
        }
        public static string F(string both, params object[] a) { return string.Format(Culture, T(both), a); }
        /// <summary>auto follows Windows: its language, or else the region it is set to.</summary>
        public static void Choose(string setting)
        {
            Greek = setting == "el" || (setting != "en" && new[] { CultureInfo.InstalledUICulture, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture }.Any(c => c.TwoLetterISOLanguageName == "el"));
        }
    }

    public static class Fmt
    {
        public static string Size(long bytes)
        {
            double kb = bytes / 1024.0;
            return kb < 1000 ? Math.Ceiling(kb).ToString("0", L.Culture) + " KB" : (kb / 1024).ToString("0.0", L.Culture) + " MB";
        }
    }

    /// <summary>One app of the list.</summary>
    public sealed class Item
    {
        public string Id, Name, Repo, File, Exe, Key, Page;
        public bool Setup;             // it comes with an installer of its own. Otherwise it is one program, put in place from here
        public string Line, About;     // in both languages
        public string Color, Ink;      // of its plate, and of the sign on it
        public string Sign;            // the sign as a path on a field of 256 by 256
        public double Turn;            // by how many degrees the sign is turned
    }

    /// <summary>A version as it lies on GitHub.</summary>
    public sealed class Release
    {
        public Version Version;
        public string Url, Sha;
        public long Size;
    }

    public static class Ver
    {
        /// <summary>From "v1.5.1", "1.5.1" or "1.5.1.0". Null when it is something else.</summary>
        public static Version Of(string s)
        {
            Match m = Regex.Match(s ?? "", @"\Av?(\d{1,6})\.(\d{1,6})(?:\.(\d{1,6}))?(?:\.\d{1,6})?\z");
            return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0) : null;
        }
    }

    /// <summary>The list of apps. It comes from the website, so that a new app shows up without a new Com-Manding.
    /// Whatever the list says, only files of ATLAS-XV on GitHub are ever taken.</summary>
    public static class Catalog
    {
        public const string Owner = "ATLAS-XV/";
        const int Format = 1;

        static string Text(IDictionary<string, object> d, string key, string rule, bool must = true)
        {
            object o;
            string s = d.TryGetValue(key, out o) ? o as string : null;
            if (s == null && !must) return null;
            if (s == null || !Regex.IsMatch(s, @"\A(?:" + rule + @")\z")) throw new FormatException(key);
            return s;
        }

        /// <summary>The apps that make sense. Null when the text is no list, or one for a newer Com-Manding.</summary>
        public static List<Item> Read(string json)
        {
            Dictionary<string, object> top;
            try { top = new JavaScriptSerializer { MaxJsonLength = 1 << 20 }.DeserializeObject(json ?? "") as Dictionary<string, object>; }
            catch (Exception ex) { if (ex is ArgumentException || ex is InvalidOperationException) return null; throw; }
            object format, apps;
            if (top == null || !top.TryGetValue("format", out format) || !(format is int) || (int)format != Format || !top.TryGetValue("apps", out apps) || !(apps is IEnumerable)) return null;
            List<Item> all = new List<Item>();
            foreach (object o in (IEnumerable)apps)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                try
                {
                    const string words = @"[^\p{Cc}\p{Cf}|]{1,300}(?:\|[^\p{Cc}\p{Cf}|]{1,300})?", colour = "#[0-9A-Fa-f]{6}";
                    Item i = new Item
                    {
                        Id = Text(d, "id", "[a-z0-9-]{1,40}"), Name = Text(d, "name", @"[A-Za-z0-9][A-Za-z0-9 .-]{0,38}[A-Za-z0-9]"),
                        Repo = Text(d, "repo", Regex.Escape(Owner) + @"[A-Za-z0-9][A-Za-z0-9._-]{0,99}"), File = Text(d, "file", @"[A-Za-z0-9][A-Za-z0-9._-]{0,80}\.exe"),
                        Setup = Text(d, "kind", "setup|program") == "setup", Line = Text(d, "line", words), About = Text(d, "about", words),
                        Page = Text(d, "page", @"https://(?:ram-ming\.github\.io|darkhorizonproject\.com|github\.com/ATLAS-XV)/[A-Za-z0-9._/-]{0,100}"),
                        Color = Text(d, "color", colour), Ink = Text(d, "ink", colour), Sign = Text(d, "sign", @"[MmLlHhVvAaCcQqZz0-9 ,.-]{3,4000}")
                    };
                    i.Exe = Text(d, "exe", @"[A-Za-z0-9][A-Za-z0-9._-]{0,80}\.exe", false) ?? i.Name + ".exe";
                    i.Key = i.Name;
                    object turn;
                    if (d.TryGetValue("turn", out turn) && (turn is int || turn is decimal)) i.Turn = Convert.ToDouble(turn, CultureInfo.InvariantCulture);
                    if (i.Name != "Com-Manding" && all.All(x => x.Id != i.Id && x.Name != i.Name)) all.Add(i);
                }
                catch (FormatException) { } // one that makes no sense does not spoil the others
            }
            return all.Count == 0 ? null : all;
        }

        /// <summary>The newest version that has the file, from what GitHub says about a project. Null when there is none.</summary>
        public static Release Newest(string json, string repo, string file)
        {
            object[] list;
            try { list = new JavaScriptSerializer { MaxJsonLength = 1 << 23 }.DeserializeObject(json ?? "") as object[]; }
            catch (Exception ex) { if (ex is ArgumentException || ex is InvalidOperationException) return null; throw; }
            Release best = null;
            foreach (Dictionary<string, object> r in (list ?? new object[0]).OfType<Dictionary<string, object>>())
            {
                object o, assets;
                Version v = Ver.Of(r.TryGetValue("tag_name", out o) ? o as string : null);
                if (v == null || (best != null && v <= best.Version) || (r.TryGetValue("draft", out o) && true.Equals(o)) || !r.TryGetValue("assets", out assets) || !(assets is object[])) continue;
                foreach (Dictionary<string, object> a in ((object[])assets).OfType<Dictionary<string, object>>())
                {
                    object name, url, size, digest;
                    if (!a.TryGetValue("name", out name) || (name as string) != file || !a.TryGetValue("browser_download_url", out url) || !a.TryGetValue("size", out size) || !(size is int) || !a.TryGetValue("digest", out digest)) continue;
                    Match sha = Regex.Match(digest as string ?? "", @"\Asha256:([0-9a-fA-F]{64})\z"); // without it the file could not be checked, so it does not count
                    if (sha.Success && (url as string ?? "").StartsWith("https://github.com/" + repo + "/releases/download/", StringComparison.Ordinal)) best = new Release { Version = v, Url = (string)url, Size = (int)size, Sha = sha.Groups[1].Value.ToLowerInvariant() };
                }
            }
            return best;
        }
    }

    /// <summary>What Com-Manding remembers: only the language.</summary>
    public static class Settings
    {
        public static string Lang(string file)
        {
            try
            {
                string l = File.Exists(file) ? File.ReadAllLines(file).FirstOrDefault(x => x.StartsWith("lang=")) : null;
                return l == "lang=en" ? "en" : l == "lang=el" ? "el" : "auto";
            }
            catch (IOException) { return "auto"; }
            catch (UnauthorizedAccessException) { return "auto"; }
        }

        public static void Save(string file, string lang)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "lang=" + lang + "\r\n");
        }
    }

    /// <summary>What may be asked of Com-Manding when it starts.</summary>
    public static class Launch
    {
        /// <summary>Started with "Run as administrator" (2 in Windows' own list). Whatever it starts would then have those rights too, and it never needs them.</summary>
        public static bool TooPowerful(int elevationType) { return elevationType == 2; }
    }
}
