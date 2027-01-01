// The window: a card for each app, and what you can do with it.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ComManding
{
    /// <summary>One card. Only what changed is drawn again.</summary>
    public sealed class Card : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public readonly Ship Ship;
        readonly Dictionary<string, object> now = new Dictionary<string, object>();

        public Card(Ship s, bool looking) { Ship = s; Set(looking); }

        object Get(string name) { object o; return now.TryGetValue(name, out o) ? o : null; }
        void Put(string name, object value)
        {
            if (now.ContainsKey(name) && Equals(now[name], value)) return;
            now[name] = value;
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name));
        }

        public Item Item { get { return (Item)Get("Item"); } }
        public string Name { get { return (string)Get("Name"); } }
        public string Line { get { return (string)Get("Line"); } }
        public string About { get { return (string)Get("About"); } }
        public string Status { get { return (string)Get("Status"); } }
        public string Act { get { return (string)Get("Act"); } }
        public string ActName { get { return (string)Get("ActName"); } }
        public string MoreName { get { return (string)Get("MoreName"); } }
        public bool CanAct { get { return true.Equals(Get("CanAct")); } }
        public double Share { get { return (double)(Get("Share") ?? 0.0); } }
        public Brush Mark { get { return (Brush)Get("Mark"); } }
        public Brush StatusInk { get { return (Brush)Get("StatusInk"); } }
        public Brush ActFill { get { return (Brush)Get("ActFill"); } }
        public Brush ActInk { get { return (Brush)Get("ActInk"); } }

        Brush colour, ink;

        public void Set(bool looking)
        {
            Ship s = Ship;
            if (Item != s.Item) { colour = Paint.B(s.Item.Color); ink = Paint.B(s.Item.Ink); }
            Phase p = s.Phase;
            bool here = s.Here != null, loud = p != Phase.Waiting && p != Phase.Getting && p != Phase.Installing && s.Wants;
            Put("Item", s.Item); Put("Name", s.Item.Name); Put("Line", L.T(s.Item.Line)); Put("About", L.T(s.Item.About));
            Put("Status", Say(s, p, looking));
            string act = L.T(p == Phase.Waiting || p == Phase.Getting ? "Stop|Διακοπή" : p == Phase.Installing ? "Installing…|Εγκαθίσταται…" : s.Behind ? "Update|Ενημέρωση" : here ? "Open|Άνοιγμα" : "Install|Εγκατάσταση");
            Put("Act", act); Put("ActName", act + ": " + s.Item.Name); Put("MoreName", L.F("More about {0}|Περισσότερα για το {0}", s.Item.Name));
            Put("CanAct", p != Phase.Installing && (here || s.New != null));
            Put("Share", p == Phase.Getting ? s.Share : p == Phase.Installing || (here && p != Phase.Waiting) ? 1.0 : 0.0);
            Put("Mark", p == Phase.Problem ? Paint.Warn : here || p == Phase.Getting || p == Phase.Installing ? colour : Paint.Line);
            Put("StatusInk", p == Phase.Problem ? Paint.Warn : Paint.Dim);
            Put("ActFill", loud ? colour : Paint.Steel);
            Put("ActInk", loud ? ink : CanAct ? Paint.Ink : Paint.Dim);
        }

        /// <summary>How it stands, in one line.</summary>
        public static string Say(Ship s, Phase p, bool looking)
        {
            if (p == Phase.Problem) return s.Why;
            if (p == Phase.Waiting) return L.T("Waits for its turn|Περιμένει τη σειρά του");
            if (p == Phase.Getting) return s.New == null ? "" : L.F("Downloading: {0:0}% of {1}|Κατεβαίνει: {0:0}% από {1}", Math.Floor(s.Share * 100), Fmt.Size(s.New.Size));
            if (p == Phase.Installing) return s.Item.Setup ? L.T("Its own installer is open. Go on there|Άνοιξε ο δικός του installer. Συνέχισε εκεί") : L.T("Going into its place|Μπαίνει στη θέση του");
            if (s.Behind) return L.F("You have {0}. Version {1} is out|Έχεις την {0}. Βγήκε η {1}", s.Here, s.New.Version);
            if (s.Here != null) return s.New == null ? L.F("Installed, version {0}|Εγκατεστημένο, έκδοση {0}", s.Here) : L.F("Installed, version {0}, the latest|Εγκατεστημένο, έκδοση {0}, η τελευταία", s.Here);
            if (s.New != null) return L.F("Version {0}, {1}|Έκδοση {0}, {1}", s.New.Version, Fmt.Size(s.New.Size));
            return looking ? L.T("Looking for the version…|Ψάχνω την έκδοση…") : L.T("Cannot be downloaded right now|Δεν μπορεί να κατέβει τώρα");
        }
    }

    sealed class Shell
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);

        public readonly Window W;
        readonly Fleet fleet;
        readonly Action<string> speak;
        readonly ObservableCollection<Card> cards = new ObservableCollection<Card>();
        readonly DispatcherTimer eye = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool loading, due;
        DateTime left;
        Action<bool> answer;

        T Get<T>(string name) where T : class
        {
            T x = W.FindName(name) as T;
            if (x == null) throw new InvalidOperationException("Window.xaml has no " + name);
            return x;
        }
        void Text(string name, string t) { TextBlock b = Get<TextBlock>(name); if (b.Text != t) b.Text = t; }
        void Click(string name, Action a) { Get<Button>(name).Click += delegate { a(); }; }
        static void Go(string page) { using (Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })) { } }

        public Shell(Fleet f, string label, Action<string> speak)
        {
            fleet = f; this.speak = speak;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) W = (Window)XamlReader.Load(s);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                W.Icon = Get<Image>("Logo").Source = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(x => x.PixelWidth).First();
            Text("Caption", label);
            Get<ItemsControl>("Cards").ItemsSource = cards;

            Click("Min", delegate { W.WindowState = WindowState.Minimized; });
            Click("Max", delegate { W.WindowState = W.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; });
            Click("Shut", delegate { W.Close(); });
            Click("Again", delegate { fleet.Look(); fleet.Check(); });
            Click("SelfUpdate", delegate { fleet.Get(fleet.Self); });
            Click("Site", delegate { Go("https://darkhorizonproject.com/"); });
            Click("Code", delegate { Go("https://github.com/ATLAS-XV/Com-Manding"); });
            Click("About", About);
            Click("All", delegate { foreach (Ship s in Next()) fleet.Get(s); });
            Click("AskYes", delegate { Answer(true); });
            Click("AskNo", delegate { Answer(false); });
            Get<ItemsControl>("Cards").AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((o, a) =>
            {
                Button b = a.OriginalSource as Button;
                Card c = b == null ? null : b.DataContext as Card;
                if (c == null) return;
                if (Equals(b.Tag, "more")) Menu(c.Ship, b); else Act(c.Ship);
            }));
            loading = true;
            Get<RadioButton>(L.Greek ? "LangEl" : "LangEn").IsChecked = true;
            loading = false;
            Get<RadioButton>("LangEl").Checked += delegate { if (!loading) speak("el"); };
            Get<RadioButton>("LangEn").Checked += delegate { if (!loading) speak("en"); };
            W.PreviewKeyDown += (o, a) => { if (a.Key == Key.Escape && answer != null) { Answer(false); a.Handled = true; } };
            W.StateChanged += delegate { Edges(); Rest(); };
            W.SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(W).Handle;
                int dark = 1, square = 1, edge = 0x00423A33;
                DwmSetWindowAttribute(h, 20, ref dark, 4);
                DwmSetWindowAttribute(h, 33, ref square, 4);
                DwmSetWindowAttribute(h, 34, ref edge, 4);
            };
            fleet.Changed = Later;
            W.Activated += delegate { Rest(); fleet.Look(); Refresh(); if ((DateTime.Now - fleet.Checked).TotalMinutes > 30 && fleet.Trouble == "") fleet.Check(); };
            W.Deactivated += delegate { left = DateTime.UtcNow; };
            eye.Tick += delegate { Rest(); if (W.WindowState != WindowState.Minimized) { fleet.Look(); Refresh(); } }; // an app can be removed in Windows Settings meanwhile
            W.Closed += delegate { eye.Stop(); };
            eye.Start();
            Refresh();
        }

        /// <summary>The wave costs a little, so it stops when you have turned to something else, such as a game.</summary>
        void Rest() { Get<Rank>("Rank").Still = W.WindowState == WindowState.Minimized || (!W.IsActive && (DateTime.UtcNow - left).TotalSeconds > 20); }

        void Edges()
        {
            bool full = W.WindowState == WindowState.Maximized; // a borderless window hangs over the edges when maximised
            Get<Grid>("Main").Margin = full ? new Thickness(29, 7, 29, 25) : new Thickness(22, 0, 22, 18);
            Get<Button>("Max").Content = full ? "\uE923" : "\uE922";
        }

        /// <summary>Takes the place of a window in the other language.</summary>
        public void Follow(Shell old)
        {
            Rect at = old.W.RestoreBounds;
            old.eye.Stop();
            W.WindowStartupLocation = WindowStartupLocation.Manual;
            W.Left = at.Left; W.Top = at.Top; W.Width = at.Width; W.Height = at.Height;
            W.WindowState = old.W.WindowState;
            Edges(); // before it is shown, Windows does not tell about the state
        }

        /// <summary>News comes from other threads, and often: drawn once per turn is enough.</summary>
        void Later()
        {
            if (due) return;
            due = true;
            W.Dispatcher.BeginInvoke((Action)delegate { due = false; Refresh(); }, DispatcherPriority.Background);
        }

        void Act(Ship s)
        {
            if (s.Phase == Phase.Waiting || s.Phase == Phase.Getting) fleet.Cancel(s);
            else if (s.Wants) fleet.Get(s);
            else if (s.Here != null) fleet.Open(s);
        }

        /// <summary>What the large button takes: first what is behind, and only when nothing is, what is missing.</summary>
        List<Ship> Next()
        {
            List<Ship> free = fleet.Ships.Where(s => s.Wants && !s.Busy).ToList(), behind = free.Where(s => s.Behind).ToList();
            return behind.Count > 0 ? behind : free;
        }

        public void Refresh()
        {
            List<Ship> ships = fleet.Ships;
            for (int i = 0; i < ships.Count; i++)
            {
                if (i < cards.Count && cards[i].Ship == ships[i]) { cards[i].Set(fleet.Checking); continue; }
                Card c = new Card(ships[i], fleet.Checking);
                if (i < cards.Count) cards[i] = c; else cards.Add(c);
            }
            while (cards.Count > ships.Count) cards.RemoveAt(cards.Count - 1);

            int here = ships.Count(s => s.Here != null), behind = ships.Count(s => s.Behind);
            Text("Here", here.ToString());
            Text("Of", L.F("OF {0}|ΑΠΟ {0}", ships.Count));
            Get<Rank>("Rank").Show(ships);
            string trouble = fleet.Trouble;
            bool busy = ships.Any(s => s.Busy);
            Text("State", trouble != "" ? trouble : fleet.Checking && fleet.Checked == default(DateTime) ? L.T("Looking for new versions…|Ψάχνω για νέες εκδόσεις…") : busy ? L.T("Working…|Δουλεύω…") : behind == 1 ? L.T("1 new version|1 νέα έκδοση") : behind > 1 ? L.F("{0} new versions|{0} νέες εκδόσεις", behind) : here == 0 ? L.T("Ready when you are|Έτοιμο, διάλεξε") : L.T("All up to date|Όλα ενημερωμένα"));
            TextBlock g = Get<TextBlock>("StateGlyph");
            g.Text = trouble != "" ? "\uE7BA" : behind > 0 ? "\uE896" : "\uE73E";
            g.Foreground = trouble != "" ? Paint.Warn : Paint.Hot;
            Text("Next", trouble != "" ? L.T("What you have still opens.|Ό,τι έχεις ανοίγει κανονικά.") : fleet.Checked == default(DateTime) ? "" : L.F("Looked at {0}.|Τελευταίος έλεγχος {0}.", fleet.Checked.ToString("HH:mm")));
            Get<Button>("Again").IsEnabled = !fleet.Checking;
            Ship me = fleet.Self;
            Button self = Get<Button>("SelfUpdate");
            self.Visibility = me.Behind ? Visibility.Visible : Visibility.Collapsed;
            if (me.Behind) { self.IsEnabled = !me.Busy; self.Content = me.Phase == Phase.Problem ? me.Why : me.Busy ? L.F("Updating: {0:0}%|Ενημερώνεται: {0:0}%", me.Share * 100) : L.F("Get Com-Manding {0}|Πάρε το Com-Manding {0}", me.New.Version); }

            List<Ship> next = Next();
            long size = next.Sum(s => s.New.Size);
            Get<Button>("All").IsEnabled = next.Count > 0;
            Text("AllText", L.T(next.Count > 0 && next[0].Behind ? "UPDATE ALL|ΕΝΗΜΕΡΩΣΗ ΟΛΩΝ" : next.Count > 0 ? "GET ALL|ΒΑΛΕ ΤΑ ΟΛΑ" : here == ships.Count ? "ALL ON BOARD|ΟΛΑ ΕΔΩ" : "GET ALL|ΒΑΛΕ ΤΑ ΟΛΑ"));
            Text("AllWhat", next.Count == 0 ? (busy ? L.T("Already on its way|Ήδη σε εξέλιξη") : here == ships.Count ? L.T("Nothing is missing|Δεν λείπει τίποτα") : L.T("Waiting for GitHub|Περιμένω το GitHub"))
                : next.Count == 1 ? L.F("{0}, {1}", next[0].Item.Name, Fmt.Size(size)) : L.F("{0} apps, {1}|{0} εφαρμογές, {1}", next.Count, Fmt.Size(size)));
        }

        // ---- the menu and the questions
        void Menu(Ship s, UIElement at)
        {
            ContextMenu m = new ContextMenu { PlacementTarget = at, Placement = PlacementMode.Bottom, Style = (Style)W.FindResource(typeof(ContextMenu)) };
            if (s.Here != null) Item(m, L.T("Open|Άνοιγμα"), !s.Busy, delegate { fleet.Open(s); });
            Item(m, L.T("Its page on the website|Η σελίδα του στο site"), true, delegate { Go(s.Item.Page); });
            Item(m, L.T("What is new|Τι άλλαξε"), true, delegate { Go("https://github.com/" + s.Item.Repo + "/releases"); });
            if (s.Here != null) Item(m, L.T("Remove…|Αφαίρεση…"), !s.Busy, delegate
            {
                if (s.Item.Setup) { fleet.Remove(s); return; } // its own remover asks
                Ask(L.F("Remove {0}?|Αφαίρεση του {0};", s.Item.Name), L.F("This deletes the program and its entry in the Start menu. What you made with it stays.|Σβήνει το πρόγραμμα και τη θέση του στο μενού Έναρξης. Ό,τι έφτιαξες με αυτό μένει."), L.T("Remove|Αφαίρεση"), L.T("Keep it|Να μείνει"), yes => { if (yes) fleet.Remove(s); });
            });
            m.IsOpen = true;
        }

        void Item(ContextMenu m, string text, bool on, Action a)
        {
            MenuItem i = new MenuItem { Header = text, IsEnabled = on, Style = (Style)W.FindResource(typeof(MenuItem)) };
            i.Click += delegate { a(); };
            m.Items.Add(i);
        }

        void About()
        {
            Ask("Com-Manding " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3), L.T(
                "All apps of ATLAS-XV in one place. Free and open source, under the MIT licence, without any warranty. This is a beta.\n\nWhen you open it, it asks GitHub and the website of ATLAS-XV what is new. They see your internet address, as with any page you open. It sends nothing about you, your PC or your apps, and does nothing while it is closed.\n\nThe installed copy updates itself when a newer Com-Manding is out. Each download is compared with the size and the SHA-256 that GitHub shows for it. If it differs, it is deleted and not opened.|" +
                "Όλες οι εφαρμογές του ATLAS-XV σε ένα μέρος. Δωρεάν και ανοιχτού κώδικα, με άδεια MIT, χωρίς καμία εγγύηση. Είναι beta.\n\nΌταν το ανοίγεις, ρωτάει το GitHub και το site του ATLAS-XV τι νέο υπάρχει. Εκείνα βλέπουν τη διεύθυνσή σου στο internet, όπως με κάθε σελίδα που ανοίγεις. Δεν στέλνει τίποτα για σένα, τον υπολογιστή ή τις εφαρμογές σου, και δεν κάνει τίποτα όσο είναι κλειστό.\n\nΤο εγκατεστημένο αντίγραφο ενημερώνεται μόνο του όταν βγει νεότερο Com-Manding. Κάθε λήψη συγκρίνεται με το μέγεθος και το SHA-256 που δείχνει το GitHub. Αν διαφέρει, σβήνεται και δεν ανοίγει."),
                null, L.T("Back|Πίσω"), delegate { });
        }

        void Ask(string title, string text, string yes, string no, Action<bool> then)
        {
            Text("AskTitle", title); Text("AskText", text); Text("AskYesText", yes ?? ""); Text("AskNoText", no);
            Get<Button>("AskYes").Visibility = yes == null ? Visibility.Collapsed : Visibility.Visible;
            Get<Grid>("Ask").Visibility = Visibility.Visible;
            Get<Grid>("Main").IsEnabled = false;
            answer = then;
            W.Dispatcher.BeginInvoke((Action)delegate { Get<Button>("AskNo").Focus(); }, DispatcherPriority.Input);
        }

        void Answer(bool yes)
        {
            Action<bool> a = answer;
            answer = null;
            Get<Grid>("Ask").Visibility = Visibility.Collapsed;
            Get<Grid>("Main").IsEnabled = true;
            if (a != null) a(yes);
        }
    }
}
