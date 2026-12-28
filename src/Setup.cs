// The installer: one window, one button. The same file, copied next to the program as Uninstall.exe, removes it again.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("Com-Manding Setup")]
[assembly: AssemblyDescription("Installs or removes Com-Manding")]

namespace ComManding
{
    sealed class SetupWindow
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);

        public readonly Window W;
        readonly Installer to;
        readonly bool remove;
        readonly string self, version, openWith;
        const string Remove = "Remove|Αφαίρεση", Again = "Try again|Δοκίμασε ξανά", Shut = "Close|Κλείσιμο", Failed = "That did not work|Κάτι δεν πήγε καλά";
        bool busy;
        Action yes;

        T Get<T>(string name) where T : class
        {
            T x = W.FindName(name) as T;
            if (x == null) throw new InvalidOperationException("Setup.xaml has no " + name);
            return x;
        }

        static Stream Part(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        static string Text(string name) { using (StreamReader r = new StreamReader(Part(name))) return r.ReadToEnd(); }

        public SetupWindow(Installer to, bool remove, string self, string trial)
        {
            this.to = to; this.remove = remove; this.self = self;
            openWith = trial == null ? "" : "--test \"" + trial + "\"";
            version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            string look = Text("Window.xaml");
            const string from = "<Window.Resources>", until = "</Window.Resources>";
            int a = look.IndexOf(from, StringComparison.Ordinal), b = look.IndexOf(until, StringComparison.Ordinal) + until.Length;
            W = (Window)XamlReader.Parse(Text("Setup.xaml").Replace("<!--styles: the same as in Window.xaml, put here at the start-->", look.Substring(a, b - a)));
            using (Stream s = Part("app.ico"))
                W.Icon = Get<Image>("Logo").Source = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
            W.SourceInitialized += delegate { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(W).Handle, 20, ref on, 4); }; // a dark frame
            W.Closing += (o, e) => e.Cancel = busy;
            Get<Button>("Min").Click += delegate { W.WindowState = WindowState.Minimized; };
            Get<Button>("Shut").Click += delegate { W.Close(); };
            Get<Button>("No").Click += delegate { W.Close(); };
            Get<Button>("Yes").Click += delegate { if (yes != null) yes(); };
            Get<TextBlock>("Sub").Text = L.F("by ATLAS-XV, beta {0}|από τον ATLAS-XV, beta {0}", version);
            Ask();
        }

        /// <summary>One page of the window, in both languages. An empty yes or where is not shown.</summary>
        void Page(string heading, string body, string where, string yesText, Action yes, string noText)
        {
            Get<TextBlock>("Heading").Text = L.T(heading);
            Get<TextBlock>("Body").Text = body;
            Get<TextBlock>("Where").Text = where;
            Get<TextBlock>("Where").Visibility = where == "" ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("YesText").Text = L.T(yesText);
            Get<Button>("Yes").Visibility = yesText == "" ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("NoText").Text = L.T(noText);
            Get<CheckBox>("Forget").Visibility = remove && yesText == Remove ? Visibility.Visible : Visibility.Collapsed;
            this.yes = yes;
        }

        void Ask()
        {
            if (remove)
            {
                Page("Remove Com-Manding?|Αφαίρεση του Com-Manding;", L.T("This deletes the program and its entry in the Start menu. The apps you got with it stay.|Σβήνει το πρόγραμμα και τη θέση του στο μενού Έναρξης. Οι εφαρμογές που πήρες με αυτό μένουν."), to.Folder, Remove, Go, "Keep it|Να μείνει");
                return;
            }
            string old = to.Installed;
            if (old == null) Page("Install Com-Manding|Εγκατάσταση Com-Manding", L.T("All apps of ATLAS-XV in one place: get them, update them and open them.\n\nFree and open source. It is installed for you only and needs no administrator. It goes online only while it is open, to ask GitHub what is new.|Όλες οι εφαρμογές του ATLAS-XV σε ένα μέρος: τις κατεβάζεις, τις ενημερώνεις και τις ανοίγεις.\n\nΔωρεάν και ανοιχτού κώδικα. Εγκαθίσταται μόνο για σένα και δεν χρειάζεται διαχειριστή. Συνδέεται μόνο όσο είναι ανοιχτό, για να ρωτήσει το GitHub τι νέο υπάρχει."), L.F("Goes to {0}|Θα μπει στο {0}", to.Folder), "Install|Εγκατάσταση", Go, "Cancel|Άκυρο");
            else Page("Update Com-Manding|Ενημέρωση Com-Manding", L.F(old == version ? "Version {1} is already here. You can install it again.|Η έκδοση {1} υπάρχει ήδη. Μπορείς να την εγκαταστήσεις ξανά." : "You have version {0}. This is version {1}.|Έχεις την έκδοση {0}. Αυτή είναι η έκδοση {1}.", old, version) + L.T(" Your settings stay as they are.\n\nIf Com-Manding is running, it closes for a moment and comes back.| Οι ρυθμίσεις σου μένουν όπως είναι.\n\nΑν το Com-Manding τρέχει, κλείνει για λίγο και ξανανοίγει."), to.Folder, old == version ? "Install again|Εγκατάσταση ξανά" : "Update|Ενημέρωση", Go, "Cancel|Άκυρο");
        }

        void Go()
        {
            bool forget = Get<CheckBox>("Forget").IsChecked == true;
            busy = true;
            Get<Button>("Yes").IsEnabled = Get<Button>("No").IsEnabled = Get<Button>("Shut").IsEnabled = Get<CheckBox>("Forget").IsEnabled = false;
            Get<TextBlock>("YesText").Text = L.T(remove ? "Removing…|Αφαιρείται…" : "Installing…|Εγκαθίσταται…");
            bool had = to.Installed != null;
            DateTime began = DateTime.UtcNow;
            new Thread(delegate()
            {
                bool stopped = false, ran = false;
                string wrong = null;
                try
                {
                    ran = to.Running;
                    stopped = to.Quit(8000);
                    if (stopped && remove) to.Uninstall(forget);
                    else if (stopped)
                    {
                        using (Stream app = Part("Com-Manding.exe")) using (Stream licence = Part("LICENSE")) to.Install(app, licence, self, version, Text("home.txt").Trim());
                        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // Windows remembers icons: without this the old one can stay in the Start menu
                        if (ran) to.Open(openWith);
                    }
                }
                catch (Exception ex) { wrong = ex.Message; }
                TimeSpan rest = TimeSpan.FromSeconds(1) - (DateTime.UtcNow - began); // it is often done at once: then a double click would press the next button too
                if (rest > TimeSpan.Zero) Thread.Sleep(rest);
                W.Dispatcher.BeginInvoke((Action)delegate { Done(stopped, wrong, had, ran); });
            }) { IsBackground = true, Name = "setup" }.Start();
        }

        void Done(bool stopped, string wrong, bool had, bool ran)
        {
            busy = false;
            Get<Button>("Yes").IsEnabled = Get<Button>("No").IsEnabled = Get<Button>("Shut").IsEnabled = Get<CheckBox>("Forget").IsEnabled = true;
            if (wrong != null) Page(Failed, wrong, to.Folder, Again, Go, Shut);
            else if (!stopped) Page("Com-Manding is still running|Το Com-Manding τρέχει ακόμα", L.T("Close its window. Then press Try again.|Κλείσε το παράθυρό του. Μετά πάτα Δοκίμασε ξανά."), "", Again, Go, Shut);
            else if (remove) { W.Closed += delegate { to.Sweep(self); }; Page("Com-Manding is removed|Το Com-Manding αφαιρέθηκε", L.T("Thank you for trying it.|Ευχαριστούμε που το δοκίμασες."), "", "", null, Shut); }
            else Page(had ? "Com-Manding is up to date|Το Com-Manding ενημερώθηκε" : "Com-Manding is installed|Το Com-Manding εγκαταστάθηκε", L.T(ran ? "It is open again.|Άνοιξε ξανά." : had ? "Your settings are as they were.|Οι ρυθμίσεις σου είναι όπως ήταν." : "You find it in the Start menu.|Θα το βρεις στο μενού Έναρξης.") + L.T("\n\nTo remove it: Windows Settings, Apps, Com-Manding.|\n\nΓια να το αφαιρέσεις: Ρυθμίσεις των Windows, Εφαρμογές, Com-Manding."), "", "Open Com-Manding|Άνοιγμα Com-Manding", OpenApp, Shut);
            Get<Button>(remove && wrong == null && stopped ? "No" : "Yes").Focus();
        }

        void OpenApp()
        {
            try { to.Open(openWith); }
            catch (Exception ex) { Page(Failed, ex.Message, to.Folder, Again, OpenApp, Shut); return; }
            W.Close();
        }
    }

    static class SetupProgram
    {
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint where);
        [DllImport("kernel32.dll")] static extern bool SetProcessMitigationPolicy(int policy, ref uint flags, int size);

        /// <summary>--uninstall: remove it. --test folder: try everything below that folder, away from the real program. --quiet: install without a window, as Com-Manding does when it updates itself. --en, --el: the language.</summary>
        [STAThread]
        static void Main(string[] args)
        {
            SetDefaultDllDirectories(0x800); // as in App.cs: it is often started from the Downloads folder, next to anything
            uint strict = 1 | 2 | 4;
            SetProcessMitigationPolicy(10, ref strict, 4);
            Start(args);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Start(string[] args)
        {
            int i = Array.IndexOf(args, "--test");
            string trial = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null, self = Assembly.GetExecutingAssembly().Location;
            Installer to = trial == null ? Installer.Real() : Installer.Trial(trial);
            L.Choose(args.Contains("--en") ? "en" : args.Contains("--el") ? "el" : Settings.Lang(Path.Combine(to.SettingsFolder, "settings.txt"))); // as chosen in the program, if it was here before
            if (Launch.TooPowerful(Rights.Elevation()))
            {
                MessageBox.Show(L.T("Com-Manding is installed for you only, and does not need an administrator.\n\nPlease start this file normally.|Το Com-Manding εγκαθίσταται μόνο για σένα και δεν χρειάζεται διαχειριστή.\n\nΆνοιξε αυτό το αρχείο κανονικά."), "Com-Manding Setup");
                return;
            }
            bool first;
            using (new Mutex(false, to.Signal + "-setup", out first))
            {
                if (!first) return; // its window is already open
                if (args.Contains("--quiet") && !args.Contains("--uninstall") && Quiet(to, self, trial)) return; // when that fails, the window says why
                bool remove = args.Contains("--uninstall") || string.Equals(self, to.Remover, StringComparison.OrdinalIgnoreCase);
                new Application().Run(new SetupWindow(to, remove, self, trial).W);
            }
        }

        /// <summary>The same as the button Install, without a question. For whoever pressed Update in Com-Manding.</summary>
        static bool Quiet(Installer to, string self, string trial)
        {
            try
            {
                bool ran = to.Running;
                if (!to.Quit(8000)) return false;
                Assembly me = Assembly.GetExecutingAssembly();
                using (Stream app = me.GetManifestResourceStream("Com-Manding.exe")) using (Stream licence = me.GetManifestResourceStream("LICENSE")) using (StreamReader home = new StreamReader(me.GetManifestResourceStream("home.txt")))
                    to.Install(app, licence, self, me.GetName().Version.ToString(3), home.ReadToEnd().Trim());
                if (ran) to.Open(trial == null ? "" : "--test \"" + trial + "\"");
                return true;
            }
            catch (Exception ex) { if (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception) return false; throw; }
        }
    }
}
