// Tests. Everything goes into a folder and a registry key of its own, and the only "GitHub" is a small server on this PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ComManding
{
    /// <summary>Answers each question with what the test has put there.</summary>
    sealed class Server
    {
        readonly TcpListener l = new TcpListener(IPAddress.Loopback, 0);
        public readonly Dictionary<string, byte[]> Pages = new Dictionary<string, byte[]>();
        public int Asked;
        public string Url { get; private set; }

        public Server()
        {
            l.Start();
            Url = "http://127.0.0.1:" + ((IPEndPoint)l.LocalEndpoint).Port + "/";
            new Thread(delegate() { try { while (true) { TcpClient c = l.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(delegate { Serve(c); }); } } catch (SocketException) { } catch (InvalidOperationException) { } }) { IsBackground = true }.Start();
        }

        void Serve(TcpClient c)
        {
            try
            {
                using (c) using (NetworkStream s = c.GetStream()) using (StreamReader r = new StreamReader(s, Encoding.ASCII))
                {
                    string path = (r.ReadLine() ?? " / ").Split(' ')[1].TrimStart('/').Split('?')[0];
                    while (!string.IsNullOrEmpty(r.ReadLine())) { }
                    Interlocked.Increment(ref Asked);
                    byte[] a;
                    lock (Pages) if (!Pages.TryGetValue(path, out a)) a = Raw("404 Not Found", "", new byte[0]);
                    s.Write(a, 0, a.Length);
                }
            }
            catch (IOException) { }
        }

        public static byte[] Raw(string code, string more, byte[] body) { return Encoding.ASCII.GetBytes("HTTP/1.1 " + code + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n" + more + "\r\n").Concat(body).ToArray(); }
        public void Page(string path, byte[] body) { lock (Pages) Pages[path] = Raw("200 OK", "", body); }
        public void Page(string path, string body) { Page(path, Encoding.UTF8.GetBytes(body)); }
        public void Answer(string path, string code, string more) { lock (Pages) Pages[path] = Raw(code, more, new byte[0]); }
        public void Stop() { l.Stop(); }
    }

    static class Tests
    {
        static int right, wrong;
        static void Ok(bool yes, string what) { if (yes) right++; else wrong++; Console.WriteLine((yes ? "OK    " : "WRONG ") + what); }
        static bool Until(Func<bool> yes, int ms) { for (Stopwatch w = Stopwatch.StartNew(); w.ElapsedMilliseconds < ms; Thread.Sleep(30)) if (yes()) return true; return yes(); }
        static string Fails(Action a) { try { a(); return "nothing"; } catch (Exception ex) { return ex.GetType().Name; } }
        static string Hash(byte[] b) { using (SHA256 h = SHA256.Create()) return string.Concat(h.ComputeHash(b).Select(x => x.ToString("x2"))); }

        static string App(string change = "", string with = "")
        {
            string a = "{\"id\":\"one\",\"name\":\"One-Two\",\"repo\":\"ATLAS-XV/One-Two\",\"kind\":\"program\",\"file\":\"One-Two.exe\",\"page\":\"https://ram-ming.github.io/one/\",\"line\":\"A|Α\",\"about\":\"B|Β\",\"color\":\"#112233\",\"ink\":\"#000000\",\"sign\":\"M1 1h2v2z\"}";
            if (change != "" && !a.Contains(change)) throw new ArgumentException(change);
            return change == "" ? a : a.Replace(change, with);
        }
        static string List(params string[] apps) { return "{\"format\":1,\"apps\":[" + string.Join(",", apps) + "]}"; }

        static string Version(string tag, string file, int size, string sha, string repo = "ATLAS-XV/One-Two", string more = "\"draft\":false,\"prerelease\":true")
        {
            return "{\"tag_name\":\"" + tag + "\"," + more + ",\"assets\":[{\"name\":\"" + file + "\",\"size\":" + size + (sha == null ? "" : ",\"digest\":\"sha256:" + sha + "\"") + ",\"browser_download_url\":\"https://github.com/" + repo + "/releases/download/" + tag + "/" + file + "\"}]}";
        }

        static void Texts()
        {
            Ok(Ver.Of("v1.5.1").Equals(new Version(1, 5, 1)) && Ver.Of("1.5.1").Equals(Ver.Of("1.5.1.0")) && Ver.Of("1.2").Equals(new Version(1, 2, 0)) && Ver.Of("v1.10.0") > Ver.Of("v1.9.9"), "versions, however they are written");
            Ok(new[] { "abc", "", null, "1.5.1-beta", "1", "v1.2.3.4.5", "1.9999999.0" }.All(v => Ver.Of(v) == null), "what is no version is none");
            Ok(L.T("Yes|Ναι") == "Yes" && L.T(null) == null && Fmt.Size(328192) == "321 KB" && Fmt.Size(1506304) == "1.4 MB", "English texts and sizes");
            L.Greek = true;
            Ok(L.T("Yes|Ναι") == "Ναι" && Fmt.Size(1506304) == "1,4 MB" && L.F("{0} apps|{0} εφαρμογές", 3) == "3 εφαρμογές", "and Greek ones");
            L.Greek = false;
        }

        static string BuiltIn() { using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("apps.json"))) return r.ReadToEnd(); }

        static void Lists()
        {
            List<Item> real = Catalog.Read(BuiltIn());
            Ok(real != null && real.Count == 5 && real.All(i => i.Repo.StartsWith("ATLAS-XV/") && i.Line.Contains('|') && i.About.Contains('|')) && real.Count(i => i.Setup) == 2, "the list that comes along makes sense: " + (real == null ? "" : string.Join(", ", real.Select(i => i.Name))));
            Ok(Catalog.Read(List(App())) != null && Catalog.Read(List(App()))[0].Exe == "One-Two.exe", "an app from outside is read");
            Ok(Catalog.Read(List(App("ram-ming.github.io", "darkhorizonproject.com"))) != null, "and its page may be at the new address of the website");
            foreach (var bad in new[] { new[] { "ATLAS-XV/One-Two", "evil/One-Two" }, new[] { "ATLAS-XV/One-Two", "ATLAS-XV/../evil/x" }, new[] { "One-Two.exe", "One-Two.bat" }, new[] { "One-Two.exe", "..\\\\x.exe" }, new[] { "https://ram-ming.github.io/one/", "https://evil.example/" }, new[] { "https://ram-ming.github.io/one/", "https://ram-ming.github.io.evil.example/" }, new[] { "https://ram-ming.github.io/one/", "https://darkhorizonproject.com.evil.example/" }, new[] { "https://ram-ming.github.io/one/", "https://darkhorizonproject_com/" },
                new[] { "M1 1h2v2z", "script" }, new[] { "\"One-Two\"", "\"Com-Manding\"" }, new[] { "\"One-Two\"", "\"..\"" }, new[] { "\"One-Two\"", "\"C:\\\\Windows\"" }, new[] { "#112233", "red" }, new[] { "\"program\"", "\"script\"" }, new[] { "\"A|Α\"", "\"A\\u202E|Α\"" } })
                Ok(Catalog.Read(List(App(bad[0], bad[1]))) == null, "refused in a list: " + bad[1]);
            Ok(Catalog.Read(List(App("ATLAS-XV/", "evil/"), App())).Count == 1 && Catalog.Read(List(App(), App())).Count == 1, "one that makes no sense does not spoil the others, and none is there twice");
            Ok(new[] { "{\"format\":2,\"apps\":[" + App() + "]}", "not json", "", null, "[]", "{\"format\":1}", "{\"format\":1,\"apps\":[]}" }.All(j => Catalog.Read(j) == null), "no list, or one for a newer Com-Manding, is no list");

            string sha = new string('a', 64), repo = "ATLAS-XV/One-Two";
            Release r = Catalog.Newest("[" + Version("v1.0.0", "x.exe", 5, sha) + "," + Version("v1.10.0", "x.exe", 7, sha) + "," + Version("v1.9.0", "x.exe", 6, sha) + "]", repo, "x.exe");
            Ok(r != null && r.Version == new Version(1, 10, 0) && r.Size == 7 && r.Sha == sha, "takes the highest version, not the first, and a beta too");
            Ok(Catalog.Newest("[" + Version("v2.0.0", "x.exe", 5, sha, repo, "\"draft\":true") + "," + Version("v1.0.0", "x.exe", 5, sha) + "]", repo, "x.exe").Version.Major == 1, "leaves out drafts");
            Ok(Catalog.Newest("[" + Version("v1.0.0", "x.exe", 5, null) + "]", repo, "x.exe") == null, "a file without a checksum does not count");
            Ok(Catalog.Newest("[" + Version("v1.0.0", "x.exe", 5, sha, "evil/One-Two") + "]", repo, "x.exe") == null && Catalog.Newest("[" + Version("v1.0.0", "y.exe", 5, sha) + "]", repo, "x.exe") == null, "nor one of another project, or another file");
            Ok(Catalog.Newest("[]", repo, "x.exe") == null && Catalog.Newest("rubbish", repo, "x.exe") == null && Catalog.Newest("{\"message\":\"no\"}", repo, "x.exe") == null, "nothing from nothing");
        }

        static void Downloads(string dir)
        {
            Net plain = new Net();
            Ok(new[] { "https://github.com/x", "https://api.github.com/x", "https://release-assets.githubusercontent.com/x", "https://ram-ming.github.io/apps.json", "https://darkhorizonproject.com/apps.json" }.All(u => plain.Trusted(new Uri(u))), "places to trust");
            Ok(plain.Trusted(new Uri(plain.List)), "and the list comes from one of them");
            Ok(!new[] { "http://github.com/x", "https://github.com.evil.example/x", "https://evilgithubusercontent.com/x", "https://github.com:444/x", "http://darkhorizonproject.com/apps.json", "https://darkhorizonproject.com.evil.example/", "https://evil-darkhorizonproject.com/", "https://x.darkhorizonproject.com/", "https://example.com/", "file:///C:/x" }.Any(u => plain.Trusted(new Uri(u))), "and places not to");

            Server s = new Server();
            Net n = new Net { Trusted = u => u.Host == "127.0.0.1", Wait = 3000 };
            byte[] file = Enumerable.Range(0, 300000).Select(i => (byte)(i * 31 >> 3)).ToArray();
            s.Page("good", file); s.Answer("moved", "302 Found", "Location: /good\r\n"); s.Answer("away", "302 Found", "Location: http://example.invalid/good\r\n"); s.Answer("circle", "302 Found", "Location: /circle\r\n");
            string to = Path.Combine(dir, "down Δοκιμή", "x.exe");
            Func<string, long, string, Release> R = (path, size, sha) => new Release { Url = s.Url + path, Size = size, Sha = sha ?? Hash(file) };
            long told = 0;
            foreach (string path in new[] { "good", "moved" })
                using (FileStream f = n.Take(R(path, file.Length, null), to, x => told = x, () => false))
                {
                    MemoryStream m = new MemoryStream(); f.CopyTo(m);
                    Ok(m.ToArray().SequenceEqual(file) && told == file.Length, "a file arrives whole: " + path);
                    Ok(Fails(delegate { File.WriteAllText(to, "swapped"); }) == "IOException" && Fails(delegate { File.Delete(to); }) == "IOException", "and cannot be swapped while it is in use");
                }
            Net.Drop(to);
            Ok(!Directory.Exists(Path.GetDirectoryName(to)), "nothing of it is left behind");
            Ok(Fails(delegate { n.Take(R("good", file.Length, new string('0', 64)), to, x => { }, () => false); }) == "WrongFile" && !File.Exists(to), "another content: refused and deleted");
            Ok(Fails(delegate { n.Take(R("good", file.Length - 1, null), to, x => { }, () => false); }) == "WrongFile" && !File.Exists(to), "longer than it should be: refused");
            Ok(Fails(delegate { n.Take(R("good", file.Length + 1, null), to, x => { }, () => false); }) == "WrongFile" && !File.Exists(to), "shorter: refused");
            Ok(Fails(delegate { n.Take(R("away", file.Length, null), to, x => { }, () => false); }) == "WrongFile", "sent on to a place that is not trusted: refused");
            Ok(Fails(delegate { n.Take(R("circle", file.Length, null), to, x => { }, () => false); }) == "WebException", "sent round in circles: gives up");
            Ok(Fails(delegate { n.Take(R("good", file.Length, null), to, x => { }, () => true); }) == "Stopped" && !File.Exists(to), "stopped when you say so");
            s.Stop();
        }

        static void Fleets(string dir, string fake)
        {
            Server s = new Server();
            Net n = new Net { Trusted = u => u.Host == "127.0.0.1", Wait = 3000, List = s.Url + "apps.json", Api = s.Url + "repos/" };
            Places at = Places.Trial(Path.Combine(dir, "fleet"));
            byte[] program = File.ReadAllBytes(fake);
            string two = App("\"kind\":\"program\"", "\"kind\":\"setup\"").Replace("One-Two", "Three-Four").Replace("\"one\"", "\"two\"");
            s.Page("apps.json", List(App(), two));
            s.Page("one.exe", program);
            Action<string> publish = v => { foreach (string a in new[] { "One-Two", "Three-Four" }) s.Page("repos/ATLAS-XV/" + a + "/releases", "[" + Version(v, a + ".exe", program.Length, Hash(program), "ATLAS-XV/" + a) + "]"); };
            publish("v1.0.0");
            Fleet f = new Fleet(n, at, BuiltIn(), new Version(1, 0, 0));
            Ok(f.Ships.Count == 5 && f.Ships.All(x => x.Here == null), "starts with the list that comes along");
            Action check = delegate { f.Check(); Until(() => !f.Checking, 8000); foreach (Ship x in f.Ships) if (x.New != null) x.New.Url = s.Url + "one.exe"; };
            check();
            Ok(f.Trouble == "" && f.Ships.Count == 2 && f.Ships.All(x => x.New != null && x.Wants && !x.Behind) && f.Self.New == null, "takes the new list and finds the versions: " + f.Trouble);

            Ship one = f.Ships[0], other = f.Ships[1];
            f.Get(one);
            Ok(Until(() => !one.Busy, 8000) && one.Phase == Phase.Still && one.Here != null && File.ReadAllBytes(one.Program).SequenceEqual(program) && File.Exists(Path.Combine(at.Menu, "One-Two.lnk")), "a program without an installer goes into its place, with an entry in the Start menu. " + one.Why);
            Ok(Until(() => !Directory.Exists(at.Downloads) || !Directory.EnumerateFileSystemEntries(at.Downloads).Any(), 4000), "the download is gone afterwards");
            using (new FileStream(one.Program, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                one.New.Version = new Version(9, 0, 0);
                f.Get(one); Until(() => !one.Busy, 8000);
                Ok(one.Phase == Phase.Problem && one.Why.Contains("is running") && Directory.GetFiles(Path.GetDirectoryName(one.Program)).Length == 1, "in use: says so, and the old one stays: " + one.Why);
            }
            f.Remove(one);
            Ok(one.Here == null && one.Phase == Phase.Still && !Directory.Exists(Path.Combine(at.Programs, "One-Two")) && !File.Exists(Path.Combine(at.Menu, "One-Two.lnk")), "removed without a trace");

            string version = "1.0.0", home = Path.Combine(dir, "setup home");
            f.Run = file =>
            {
                Directory.CreateDirectory(home); File.Copy(fake, Path.Combine(home, "Three-Four.exe"), true);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(at.Keys + @"\Three-Four")) { k.SetValue("InstallLocation", home); k.SetValue("DisplayVersion", version); }
                return Process.Start(new ProcessStartInfo(file, "4000") { UseShellExecute = false, CreateNoWindow = true });
            };
            Stopwatch w = Stopwatch.StartNew();
            f.Get(other);
            Ok(Until(() => !other.Busy, 8000) && other.Phase == Phase.Still && other.Here != null && other.Here.Major == 1 && w.ElapsedMilliseconds < 3500, "an installer that stays open does not hold up the next app: " + w.ElapsedMilliseconds + " ms " + other.Why);
            Ok(Until(() => !Directory.Exists(at.Downloads) || !Directory.EnumerateFileSystemEntries(at.Downloads).Any(), 9000), "and its file goes when it has closed");
            publish("v1.1.0"); check();
            Ok(other.Behind && !one.Behind && one.Wants, "notices a newer version");
            f.Run = file => Process.Start(new ProcessStartInfo(file, "0") { UseShellExecute = false, CreateNoWindow = true });
            f.Get(other); Until(() => !other.Busy, 8000);
            Ok(other.Behind && other.Phase == Phase.Still, "an installer that was closed without installing changes nothing");
            Registry.CurrentUser.DeleteSubKeyTree(at.Keys + @"\Three-Four"); f.Look();
            Ok(other.Here == null, "notices that an app was removed elsewhere");

            s.Page("one.exe", program.Select(b => (byte)(b ^ 1)).ToArray()); check();
            f.Get(one); Until(() => !one.Busy, 8000);
            Ok(one.Phase == Phase.Problem && one.Here == null && !Directory.Exists(Path.Combine(at.Programs, "One-Two")), "a changed file is never put in place: " + one.Why);

            s.Page("repos/ATLAS-XV/Com-Manding/releases", "[" + Version("v1.2.0", "Com-Manding-Setup.exe", program.Length, Hash(program), "ATLAS-XV/Com-Manding") + "]");
            s.Page("setup.exe", program);
            check();
            f.Self.New.Url = s.Url + "setup.exe";
            Ok(f.Self.Behind && f.Self.Here.Major == 1 && f.Self.Here.Minor == 0, "sees that Com-Manding itself is behind");
            bool ran = false;
            f.Run = file => { ran = true; return Process.Start(new ProcessStartInfo(file, "0") { UseShellExecute = false, CreateNoWindow = true }); };
            f.MaybeSelf();
            Ok(!ran && !f.Self.Busy, "a copy that is not the installed one does not update itself");
            f.AutoSelf = true;
            f.Self.New.Sha = new string('0', 64);
            f.MaybeSelf();
            Ok(Until(() => !f.Self.Busy, 8000) && !ran && f.Self.Phase == Phase.Problem, "auto-update refuses a file whose checksum does not match: " + f.Self.Why);
            f.Self.Phase = Phase.Still; f.Self.Why = "";
            f.Self.New.Sha = Hash(program);
            f.Self.New.Version = new Version(1, 0, 0);
            f.MaybeSelf();
            Ok(!ran && !f.Self.Busy, "does not take a version that is not newer");
            f.Self.New.Version = new Version(1, 2, 0);
            f.MaybeSelf();
            Ok(Until(() => ran && !f.Self.Busy, 8000) && f.Self.Phase == Phase.Still, "the installed copy takes a newer Com-Manding by itself: " + f.Self.Why);

            s.Answer("repos/ATLAS-XV/One-Two/releases", "403 Forbidden", ""); check();
            Ok(f.Trouble.Contains("break") && f.Ships.Count == 2, "GitHub has enough: " + f.Trouble);
            s.Stop(); check();
            Ok(f.Trouble.Contains("No connection") && f.Ships.Count == 2 && f.Ships[1].New != null, "offline: " + f.Trouble);
            Fleet g = new Fleet(n, at, BuiltIn(), new Version(1, 0, 0));
            Ok(g.Ships.Count == 2 && g.Ships[0].Item.Name == "One-Two", "remembers the last list for the next time");
            File.WriteAllText(at.List, "{ broken");
            Ok(new Fleet(n, at, BuiltIn(), new Version(1, 0, 0)).Ships.Count == 5, "a broken one is no harm");
        }

        static void Installs(string dir, string fake)
        {
            Installer to = Installer.Trial(Path.Combine(dir, "own Δοκιμή (1)"));
            using (MemoryStream app = new MemoryStream(new byte[] { 1, 2, 3 })) using (MemoryStream licence = new MemoryStream(new byte[] { 4 })) to.Install(app, licence, fake, "1.0.0", "https://github.com/ATLAS-XV/Com-Manding");
            Ok(to.Installed == "1.0.0" && File.Exists(to.App) && File.Exists(to.Remover) && File.Exists(to.Link), "Com-Manding itself is installed");
            using (MemoryStream app = new MemoryStream(new byte[] { 1, 2, 3, 4 })) using (MemoryStream licence = new MemoryStream(new byte[] { 4 })) to.Install(app, licence, fake, "1.1.0", "");
            Ok(to.Installed == "1.1.0" && new FileInfo(to.App).Length == 4 && Directory.GetFiles(to.Folder).Length == 3, "an update leaves nothing extra");
            Settings.Save(Path.Combine(to.SettingsFolder, "settings.txt"), "el");
            Ok(Settings.Lang(Path.Combine(to.SettingsFolder, "settings.txt")) == "el" && Settings.Lang("nowhere") == "auto", "the language is remembered");
            to.Uninstall(false); to.Sweep(fake);
            Ok(to.Installed == null && !Directory.Exists(to.Folder) && !File.Exists(to.Link) && Directory.Exists(to.SettingsFolder), "removed, and the settings stay when you want that");
            to.Uninstall(true);
            Ok(!Directory.Exists(to.SettingsFolder), "or go too");
        }

        static int Main()
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            L.Greek = false;
            string here = AppDomain.CurrentDomain.BaseDirectory, dir = Path.Combine(here, "work"), fake = Path.Combine(here, "Fake.exe");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            try { Texts(); Lists(); Downloads(dir); Fleets(dir, fake); Installs(dir, fake); }
            catch (Exception ex) { Ok(false, "stopped: " + ex); }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Com-Manding-test", false);
                for (int i = 0; i < 20 && Directory.Exists(dir); i++) try { Directory.Delete(dir, true); } catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException)) throw; Thread.Sleep(300); }
            }
            Console.WriteLine("\n" + right + " right, " + wrong + " wrong");
            return wrong == 0 ? 0 : 1;
        }
    }
}
