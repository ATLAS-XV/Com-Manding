// The only part that uses the internet: it reads the list and the versions, and takes files. It sends nothing but the question itself.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ComManding
{
    /// <summary>The file is not the one that GitHub describes.</summary>
    public sealed class WrongFile : Exception { public WrongFile(string why) : base(why) { } }
    public sealed class Stopped : Exception { }

    public sealed class Net
    {
        // Tests point these at a small server of their own.
        public string List = "https://darkhorizonproject.com/apps.json", Api = "https://api.github.com/repos/";
        public Func<Uri, bool> Trusted = u => u.Scheme == "https" && u.IsDefaultPort && (u.Host == "github.com" || u.Host == "api.github.com" || u.Host == "ram-ming.github.io" || u.Host == "darkhorizonproject.com" || u.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal));
        public int Wait = 15000;

        static Net()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 8;
        }

        /// <summary>Follows a file to where GitHub keeps it, but asks at each step whether that is still a place to trust.</summary>
        HttpWebResponse Ask(string url)
        {
            Uri u = new Uri(url);
            for (int hop = 0; hop < 6; hop++)
            {
                if (!Trusted(u)) throw new WrongFile(L.T("The file would come from a place that is not GitHub|Το αρχείο θα ερχόταν από μέρος που δεν είναι το GitHub"));
                HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u);
                q.UserAgent = "Com-Manding"; // GitHub wants a name. The same for everyone
                q.AllowAutoRedirect = false;
                q.Timeout = q.ReadWriteTimeout = Wait;
                q.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                HttpWebResponse a = (HttpWebResponse)q.GetResponse();
                int code = (int)a.StatusCode;
                if (code == 200) return a;
                string to = a.Headers["Location"];
                a.Dispose();
                if (code < 300 || code > 399 || string.IsNullOrEmpty(to)) throw new WebException("HTTP " + code);
                u = new Uri(u, to);
            }
            throw new WebException("HTTP 3xx");
        }

        public string Text(string url, int max = 4 << 20)
        {
            using (HttpWebResponse a = Ask(url)) using (Stream s = a.GetResponseStream()) using (MemoryStream m = new MemoryStream())
            {
                byte[] b = new byte[16384];
                for (int n = s.Read(b, 0, b.Length); n > 0; n = s.Read(b, 0, b.Length)) { m.Write(b, 0, n); if (m.Length > max) throw new WebException("too long"); }
                return new UTF8Encoding(false).GetString(m.ToArray()).TrimStart('\uFEFF');
            }
        }

        /// <summary>Takes a file and hands it back open, so that nobody can swap it between the check and the use. Anything but the exact file is an error, and is deleted.</summary>
        public FileStream Take(Release r, string to, Action<long> so, Func<bool> stop)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            try
            {
                using (HttpWebResponse a = Ask(r.Url)) using (Stream s = a.GetResponseStream()) using (FileStream f = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] b = new byte[65536];
                    long all = 0;
                    Stopwatch told = Stopwatch.StartNew();
                    for (int n = s.Read(b, 0, b.Length); n > 0; n = s.Read(b, 0, b.Length))
                    {
                        if (stop()) throw new Stopped();
                        all += n;
                        if (all > r.Size) break;
                        f.Write(b, 0, n);
                        if (told.ElapsedMilliseconds > 60) { so(all); told.Restart(); }
                    }
                    if (all != r.Size) throw new WrongFile(L.T("The download is not complete|Η λήψη δεν ολοκληρώθηκε"));
                }
                so(r.Size);
                FileStream open = new FileStream(to, FileMode.Open, FileAccess.Read, FileShare.Read);
                try
                {
                    using (SHA256 h = SHA256.Create())
                        if (string.Concat(h.ComputeHash(open).Select(x => x.ToString("x2"))) != r.Sha) throw new WrongFile(L.T("The file is not the one that GitHub describes|Το αρχείο δεν είναι αυτό που περιγράφει το GitHub"));
                    open.Position = 0;
                    return open;
                }
                catch (Exception) { open.Dispose(); throw; }
            }
            catch (Exception) { Drop(to); throw; }
        }

        /// <summary>Deletes a download and its folder. An antivirus may be reading it for a moment.</summary>
        public static void Drop(string file)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                try { File.Delete(file); string d = Path.GetDirectoryName(file); if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); return; }
                catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException)) throw; }
                Thread.Sleep(250);
            }
        }

        /// <summary>What went wrong, in plain words.</summary>
        public static string Say(Exception ex)
        {
            WebException w = ex as WebException;
            if (w == null) return ex.Message;
            HttpWebResponse a = w.Response as HttpWebResponse;
            if (a != null && ((int)a.StatusCode == 403 || (int)a.StatusCode == 429)) return L.T("GitHub asks for a break. Try again in an hour|Το GitHub ζητάει ένα διάλειμμα. Δοκίμασε ξανά σε μία ώρα");
            return a != null ? L.F("GitHub answered with error {0}. Try again later|Το GitHub απάντησε με σφάλμα {0}. Δοκίμασε αργότερα", (int)a.StatusCode) : L.T("No connection to GitHub|Δεν υπάρχει σύνδεση με το GitHub");
        }
    }
}
