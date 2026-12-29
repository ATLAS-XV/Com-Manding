// Start: one window, no icon next to the clock. When it is closed, nothing of it runs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Com-Manding")]
[assembly: AssemblyDescription("Gets, updates and opens the apps of ATLAS-XV")]

namespace ComManding
{
    static class Program
    {
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint where);
        [DllImport("kernel32.dll")] static extern bool SetProcessMitigationPolicy(int policy, ref uint flags, int size);

        internal static string Part(string name)
        {
            using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name))) return r.ReadToEnd();
        }

        /// <summary>--test folder: installs into that folder, away from the real apps. --demo: made-up versions and no internet, for pictures. --en, --el: the language, this time only.</summary>
        [STAThread]
        static void Main(string[] args)
        {
            SetDefaultDllDirectories(0x800); // before anything else loads: libraries by name come only from Windows' own folder
            uint strict = 1 | 2 | 4; // and no code from another computer, from a file a browser wrote in its sandbox, or before Windows' own
            SetProcessMitigationPolicy(10, ref strict, 4);
            Start(args);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Start(string[] args)
        {
            int i = Array.IndexOf(args, "--test");
            bool demo = args.Contains("--demo"), test = demo || i >= 0;
            string trial = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null;
            Places at = trial == null ? Places.Real() : Places.Trial(trial);
            L.Choose(args.Contains("--en") ? "en" : args.Contains("--el") ? "el" : Settings.Lang(at.Settings));
            if (Launch.TooPowerful(Rights.Elevation()))
            {
                MessageBox.Show(L.T("Com-Manding does not run as administrator, because the apps it opens would get those rights too.\n\nPlease start it normally.|Το Com-Manding δεν τρέχει ως διαχειριστής, γιατί θα έπαιρναν αυτά τα δικαιώματα και οι εφαρμογές που ανοίγει.\n\nΆνοιξέ το κανονικά."), "Com-Manding");
                return;
            }
            string name = "Local\\Com-Manding" + (test ? "-test" : "");
            bool first, made;
            EventWaitHandle show, leave;
            try { show = new EventWaitHandle(false, EventResetMode.AutoReset, name, out first); leave = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-quit", out made); }
            catch (Exception ex)
            {
                if (!(ex is UnauthorizedAccessException || ex is WaitHandleCannotBeOpenedException || ex is IOException)) throw;
                MessageBox.Show(L.T("Another program uses the name of Com-Manding.|Κάποιο άλλο πρόγραμμα χρησιμοποιεί το όνομα του Com-Manding."), "Com-Manding");
                return;
            }
            using (show) using (leave)
            {
                if (!first) { show.Set(); return; } // already open: just show it
                Version own = Assembly.GetExecutingAssembly().GetName().Version;
                Fleet fleet = new Fleet(new Net(), at, Part("apps.json"), new Version(own.Major, own.Minor, own.Build));
                string here = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
                string home = Path.GetFullPath(Path.Combine(at.Programs, "Com-Manding", "Com-Manding.exe"));
                fleet.AutoSelf = !demo && string.Equals(here, home, StringComparison.OrdinalIgnoreCase);
                if (demo) Demo.Fill(fleet);
                fleet.Sweep();

                Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                string label = test && !demo ? "test|δοκιμή" : "by ATLAS-XV, beta|από τον ATLAS-XV, beta";
                Shell shell = null;
                Action<Shell> build = null;
                Action<string> speak = lang =>
                {
                    bool was = L.Greek;
                    try { if (!demo) Settings.Save(at.Settings, lang); }
                    catch (Exception ex) { if (!(ex is IOException || ex is UnauthorizedAccessException)) throw; } // then it holds until it is closed
                    L.Choose(lang);
                    if (L.Greek != was) app.Dispatcher.BeginInvoke((Action)delegate { build(shell); });
                };
                build = old =>
                {
                    Shell mine = shell = new Shell(fleet, L.T(label), speak);
                    mine.W.Closed += delegate { if (shell == mine) app.Shutdown(); };
                    if (old != null) mine.Follow(old);
                    mine.W.Show();
                    if (old != null) old.W.Close();
                };
                RegisteredWaitHandle a = ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    app.Dispatcher.BeginInvoke((Action)delegate { if (shell.W.WindowState == WindowState.Minimized) shell.W.WindowState = WindowState.Normal; shell.W.Activate(); });
                }, null, -1, false);
                RegisteredWaitHandle b = ThreadPool.RegisterWaitForSingleObject(leave, delegate { app.Dispatcher.BeginInvoke((Action)delegate { shell.W.Close(); }); }, null, -1, true);
                app.Startup += delegate { build(null); fleet.Check(); };
                app.Run();
                a.Unregister(null);
                b.Unregister(null);
            }
        }
    }

    /// <summary>Made-up versions, so that the window can be tried and photographed without the internet.</summary>
    static class Demo
    {
        public static void Fill(Fleet f)
        {
            f.Play = s =>
            {
                for (s.Phase = Phase.Getting; s.Share < 1 && !s.Stop; s.Share += .02) { f.Changed(); Thread.Sleep(45); }
                if (!s.Stop) { s.Phase = Phase.Installing; f.Changed(); Thread.Sleep(600); s.Here = s.New.Version; }
                s.Share = 0; s.Phase = Phase.Still; f.Changed();
            };
            f.Checked = DateTime.Now;
            int n = 0;
            foreach (Ship s in f.Ships)
            {
                s.New = new Release { Version = new Version(1, 4 - n, n), Size = 1500000 - 560000 * n, Url = "", Sha = "" };
                s.Here = n == 0 ? s.New.Version : n == 1 ? new Version(1, 2, 0) : null;
                s.Program = null;
                n++;
            }
        }
    }
}
