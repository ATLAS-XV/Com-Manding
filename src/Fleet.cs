// The apps as they stand on this PC, and what can be done with them: get, update, open, remove. One thing at a time.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace ComManding
{
    public enum Phase { Still, Waiting, Getting, Installing, Problem }

    /// <summary>One app: what is here, and what is new.</summary>
    public sealed class Ship
    {
        public Item Item;
        public Version Here;      // the installed version, or null
        public string Program;    // where it is installed
        public Release New;       // the newest one on GitHub, or null when that is not known
        public volatile Phase Phase;
        public double Share;      // of the download
        public string Why = "";   // what went wrong
        internal volatile bool Stop;

        public bool Behind { get { return Here != null && New != null && New.Version > Here; } }
        public bool Wants { get { return New != null && (Here == null || New.Version > Here); } }
        public bool Busy { get { return Phase == Phase.Waiting || Phase == Phase.Getting || Phase == Phase.Installing; } }
    }

    /// <summary>Where things are on this PC. Tests have a folder and a registry key of their own.</summary>
    public sealed class Places
    {
        public string Programs, Menu, Own, Keys;

        public static Places Real()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return new Places { Programs = Path.Combine(local, "Programs"), Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs), Own = Path.Combine(local, "Com-Manding"), Keys = @"Software\Microsoft\Windows\CurrentVersion\Uninstall" };
        }

        public static Places Trial(string folder)
        {
            return new Places { Programs = Path.Combine(folder, "Programs"), Menu = Path.Combine(folder, "Menu"), Own = Path.Combine(folder, "Own"), Keys = @"Software\Com-Manding-test\Uninstall" };
        }

        public string Settings { get { return Path.Combine(Own, "settings.txt"); } }
        public string Downloads { get { return Path.Combine(Own, "Downloads"); } }
        public string List { get { return Path.Combine(Own, "apps.json"); } }
    }

    public sealed class Fleet
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string from, string to, uint how);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);

        // Com-Manding itself is no part of the list: a list from outside has no say in it.
        static readonly Item Me = new Item { Id = "com-manding", Name = "Com-Manding", Key = "Com-Manding", Repo = Catalog.Owner + "Com-Manding", File = "Com-Manding-Setup.exe", Exe = "Com-Manding.exe", Setup = true, Page = "https://github.com/ATLAS-XV/Com-Manding" };

        public readonly Net Net;
        public readonly Places At;
        public volatile List<Ship> Ships = new List<Ship>();
        public readonly Ship Self;                    // Com-Manding itself
        public Action Changed = delegate { };         // comes from any thread
        public Func<string, Process> Run;             // starts a finished setup. Tests put something else here
        public bool AutoSelf;                         // this process is the installed copy: a newer Com-Manding is taken by itself
        public volatile bool Checking;
        public volatile string Trouble = "";          // why the last look at GitHub did not work
        public DateTime Checked;                      // when it last did
        public bool Demo { get { return Play != null; } } // made-up versions: nothing is taken, opened or removed
        public Action<Ship> Play;                     // what is shown then instead of a download

        readonly BlockingCollection<Action> jobs = new BlockingCollection<Action>();

        public Fleet(Net net, Places at, string builtIn, Version own)
        {
            Net = net; At = at;
            Self = new Ship { Item = Me, Here = own };
            string saved = null;
            try { if (File.Exists(at.List)) saved = File.ReadAllText(at.List); }
            catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException)) throw; }
            Take(Catalog.Read(saved) ?? Catalog.Read(builtIn));
            Look();
            new Thread(delegate() { foreach (Action a in jobs.GetConsumingEnumerable()) a(); }) { IsBackground = true, Name = "fleet" }.Start();
        }

        /// <summary>A new list. What is known about an app stays with it.</summary>
        void Take(List<Item> list)
        {
            List<Ship> old = Ships, now = new List<Ship>();
            foreach (Item i in list)
            {
                Ship s = old.FirstOrDefault(x => x.Item.Id == i.Id);
                if (s == null || (s.Item.Repo != i.Repo && !s.Busy)) s = new Ship();
                if (!s.Busy) s.Item = i; // not while it is being installed
                now.Add(s);
            }
            now.AddRange(old.Where(s => s.Busy && !now.Contains(s)));
            Ships = now;
        }

        // ---- what is here
        /// <summary>Looks again which apps are installed. They can come and go without Com-Manding.</summary>
        public void Look()
        {
            if (Demo) return;
            foreach (Ship s in Ships)
            {
                string program = null;
                Version here = s.Item.Setup ? Installed(s.Item, out program) : Placed(s.Item, out program);
                s.Program = here == null ? null : program;
                s.Here = here;
            }
        }

        Version Installed(Item i, out string program)
        {
            program = null;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(At.Keys + "\\" + i.Key))
            {
                string folder = k == null ? null : k.GetValue("InstallLocation") as string;
                if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder) || !File.Exists(Path.Combine(folder, i.Exe))) return null;
                program = Path.Combine(folder, i.Exe);
                return Ver.Of(k.GetValue("DisplayVersion") as string) ?? new Version(0, 0, 0);
            }
        }

        string Home(Item i) { return Path.Combine(At.Programs, i.Name); }
        string Link(Item i) { return Path.Combine(At.Menu, i.Name + ".lnk"); }

        Version Placed(Item i, out string program)
        {
            program = Path.Combine(Home(i), i.Exe);
            return File.Exists(program) ? Ver.Of(FileVersionInfo.GetVersionInfo(program).FileVersion) ?? new Version(0, 0, 0) : null;
        }

        // ---- what is new
        public void Check()
        {
            if (Checking || Demo) return;
            Checking = true; Trouble = "";
            Changed();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string trouble = "";
                bool looked = false;
                try
                {
                    try
                    {
                        string json = Net.Text(Net.List, 1 << 20);
                        List<Item> list = Catalog.Read(json);
                        if (list != null) { Take(list); Keep(json); Look(); }
                    }
                    catch (Exception ex) { if (!Expected(ex)) throw; } // the list of last time does as well
                    int answers = 0;
                    foreach (Ship s in Ships.Concat(new[] { Self }))
                    {
                        try
                        {
                            Release r = Catalog.Newest(Net.Text(Net.Api + s.Item.Repo + "/releases?per_page=10"), s.Item.Repo, s.Item.File);
                            answers++;
                            if (r != null) s.New = r;
                            Changed();
                        }
                        catch (Exception ex)
                        {
                            if (!Expected(ex)) throw;
                            System.Net.WebException w = ex as System.Net.WebException;
                            System.Net.HttpWebResponse a = w == null ? null : w.Response as System.Net.HttpWebResponse;
                            if (a != null && a.StatusCode == System.Net.HttpStatusCode.NotFound) { answers++; continue; } // a project that is not there yet
                            trouble = Net.Say(ex);
                            break; // the others would say the same
                        }
                    }
                    if (trouble == "" && answers > 0) { Checked = DateTime.Now; looked = true; }
                }
                finally { Trouble = trouble; Checking = false; Changed(); }
                if (looked) MaybeSelf();
            });
        }

        /// <summary>The installed copy takes a newer Com-Manding by itself. A copy that was only unpacked does not. After a failed try it waits for you.</summary>
        public void MaybeSelf()
        {
            if (Demo || !AutoSelf || Self.Busy || !Self.Behind || Self.Phase == Phase.Problem) return;
            Get(Self);
        }

        static bool Expected(Exception ex) { return ex is System.Net.WebException || ex is IOException || ex is WrongFile || ex is UnauthorizedAccessException; }

        /// <summary>A release that can be checked: a version, a size, a SHA-256, and an address. Without those it is not taken.</summary>
        static bool Sound(Release r)
        {
            return r != null && r.Version != null && r.Size > 0 && r.Sha != null && System.Text.RegularExpressions.Regex.IsMatch(r.Sha, @"\A[0-9a-f]{64}\z") && !string.IsNullOrEmpty(r.Url);
        }

        void Keep(string json)
        {
            try { Directory.CreateDirectory(At.Own); File.WriteAllText(At.List, json); }
            catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException)) throw; } // next time it is asked again
        }

        // ---- getting one
        public void Get(Ship s)
        {
            if (s.Busy || s.New == null) return;
            s.Stop = false; s.Share = 0; s.Why = ""; s.Phase = Phase.Waiting;
            Changed();
            jobs.Add(delegate { if (Demo) Play(s); else Bring(s); });
        }

        public void Cancel(Ship s) { if (s.Phase == Phase.Waiting || s.Phase == Phase.Getting) s.Stop = true; }

        void Bring(Ship s)
        {
            string file = Path.Combine(At.Downloads, Guid.NewGuid().ToString("N"), s.Item.File);
            Process still = null; // a setup that is done but stays open
            try
            {
                if (s.Stop) throw new Stopped();
                Release r = s.New;
                if (!Sound(r) || (s == Self && (Self.Here == null || r.Version <= Self.Here))) throw new WrongFile(L.T("The file is not the one that GitHub describes|Το αρχείο δεν είναι αυτό που περιγράφει το GitHub"));
                s.Phase = Phase.Getting; Changed();
                using (FileStream f = Net.Take(r, file, n => { s.Share = (double)n / Math.Max(1, r.Size); Changed(); }, () => s.Stop))
                {
                    s.Phase = Phase.Installing; s.Share = 1; Changed();
                    if (s.Item.Setup) still = Setup(s, r, file); else Put(s.Item, f);
                }
                Look();
                s.Phase = Phase.Still;
            }
            catch (Stopped) { s.Phase = Phase.Still; }
            catch (Exception ex)
            {
                if (!Expected(ex) && !(ex is Win32Exception)) throw;
                s.Why = Net.Say(ex); s.Phase = Phase.Problem;
            }
            finally
            {
                s.Share = 0;
                Changed();
                if (still == null) Net.Drop(file);
                else ThreadPool.QueueUserWorkItem(delegate { using (still) still.WaitForExit(); Net.Drop(file); }); // the next app does not have to wait for that
            }
        }

        /// <summary>The app's own installer does the rest. --quiet: without a window, for those that know the word. The others show theirs.</summary>
        Process Setup(Ship s, Release r, string file)
        {
            Process p = Run != null ? Run(file) : Process.Start(new ProcessStartInfo(file, "--quiet " + (L.Greek ? "--el" : "--en")) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file) });
            while (!p.WaitForExit(500))
            {
                if (s == Self) continue; // that one is about to close us
                Look();
                if (s.Here != null && s.Here >= r.Version) return p; // done, but it stays open to offer a button
            }
            p.Dispose();
            return null;
        }

        /// <summary>An app without an installer: one program, in a folder of its own and with an entry in the Start menu.</summary>
        void Put(Item i, Stream from)
        {
            string to = Path.Combine(Home(i), i.Exe), fresh = to + ".new";
            Directory.CreateDirectory(Home(i));
            using (FileStream s = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None)) from.CopyTo(s);
            for (int tries = 0; !MoveFileEx(fresh, to, 1 | 8); tries++)
            {
                if (tries < 8) { Thread.Sleep(250); continue; }
                File.Delete(fresh);
                throw new IOException(L.F("{0} is running. Close it and try again|Το {0} τρέχει. Κλείσ' το και δοκίμασε ξανά", i.Name));
            }
            Directory.CreateDirectory(At.Menu);
            Shortcut.Write(Link(i), to, L.T(i.Line));
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // Windows remembers icons
        }

        // ---- opening and removing
        public void Open(Ship s)
        {
            if (Demo || s.Program == null) return;
            Try(s, delegate { using (Process.Start(new ProcessStartInfo(s.Program) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(s.Program) })) { } });
        }

        /// <summary>Those with an installer have a remover of their own, which asks. The others are deleted here, after a question in the window.</summary>
        public void Remove(Ship s)
        {
            if (Demo || s.Program == null || s.Busy) return;
            Try(s, delegate
            {
                if (s.Item.Setup)
                {
                    string own = Path.Combine(Path.GetDirectoryName(s.Program), "Uninstall.exe");
                    using (Process.Start(new ProcessStartInfo(own, "--uninstall") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(own) })) { }
                    return;
                }
                try { File.Delete(Path.Combine(Home(s.Item), s.Item.Exe)); }
                catch (UnauthorizedAccessException) { throw new IOException(L.F("{0} is running. Close it and try again|Το {0} τρέχει. Κλείσ' το και δοκίμασε ξανά", s.Item.Name)); }
                if (File.Exists(Link(s.Item))) File.Delete(Link(s.Item));
                if (!Directory.EnumerateFileSystemEntries(Home(s.Item)).Any()) Directory.Delete(Home(s.Item));
                Look();
            });
        }

        void Try(Ship s, Action a)
        {
            try { a(); if (!s.Busy) { s.Phase = Phase.Still; s.Why = ""; } }
            catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception)) throw; s.Why = ex.Message; s.Phase = Phase.Problem; }
            Changed();
        }

        /// <summary>What an earlier run could not delete.</summary>
        public void Sweep()
        {
            try { if (Directory.Exists(At.Downloads)) Directory.Delete(At.Downloads, true); }
            catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException)) throw; }
        }
    }
}
