// What is drawn by hand: steel plates, the badge of each app, and the rank.
// The plates come from Ram-Ming (MIT, ATLAS-XV), so that all of them look like one family.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace ComManding
{
    /// <summary>A text in the window: {a:S 'English|Greek'}</summary>
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class S : MarkupExtension
    {
        readonly string both;
        public S(string both) { this.both = both; }
        public override object ProvideValue(IServiceProvider p) { return L.T(both); }
    }

    static class Paint
    {
        public static readonly Brush Ink = B("#F2F5F7"), Dim = B("#9AA8B5"), Hot = B("#38A8FF"), Steel = B("#222B34"), Line = B("#33404C"), Warn = B("#FF7A4D");

        public static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        public static Brush B(string s) { return B(C(s)); }
        public static Brush B(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }

        /// <summary>A plate with two corners cut off, like armour.</summary>
        public static Geometry Cut(Rect r, double cut)
        {
            cut = Math.Max(0, Math.Min(cut, Math.Min(r.Width, r.Height) * 0.45));
            return Poly(r.Left, r.Top, r.Right - cut, r.Top, r.Right, r.Top + cut, r.Right, r.Bottom, r.Left + cut, r.Bottom, r.Left, r.Bottom - cut);
        }

        public static Geometry Poly(params double[] xy)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(xy[0], xy[1]), true, true);
                for (int i = 2; i < xy.Length; i += 2) c.LineTo(new Point(xy[i], xy[i + 1]), true, true);
            }
            g.Freeze();
            return g;
        }

        /// <summary>The sign of an app, on a field of 256 by 256. Null when the path makes no sense.</summary>
        public static Geometry Sign(Item i)
        {
            try
            {
                Geometry g = Geometry.Parse(i.Sign).Clone();
                if (i.Turn != 0) g.Transform = new RotateTransform(i.Turn, 128, 128);
                g.Freeze();
                return g;
            }
            catch (FormatException) { return null; }
        }
    }

    public sealed class Plate : Decorator
    {
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(Plate), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty CutProperty = DependencyProperty.Register("Cut", typeof(double), typeof(Plate), new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }
        public double Cut { get { return (double)GetValue(CutProperty); } set { SetValue(CutProperty, value); } }
        protected override void OnRender(DrawingContext d) { d.DrawGeometry(Fill, null, Paint.Cut(new Rect(RenderSize), Cut)); }
    }

    /// <summary>Something that moves to a new value in a moment, and stands still otherwise.</summary>
    public abstract class Moving : FrameworkElement
    {
        readonly Stopwatch clock = new Stopwatch();
        double from, to;
        bool running;
        const double Long = .45;

        protected double Now { get; private set; }

        protected void Go(double value, bool atOnce)
        {
            if (atOnce || !SystemParameters.ClientAreaAnimation || !IsVisible) { Stand(); Now = from = to = value; InvalidateVisual(); return; }
            if (value == to) return;
            from = Now; to = value;
            clock.Restart();
            if (!running) { running = true; CompositionTarget.Rendering += Frame; }
        }

        void Stand() { if (running) { running = false; CompositionTarget.Rendering -= Frame; } }

        void Frame(object o, EventArgs e)
        {
            double p = Math.Min(1, clock.Elapsed.TotalSeconds / Long);
            Now = from + (to - from) * (1 - Math.Pow(1 - p, 3));
            InvalidateVisual();
            if (p >= 1) Stand();
        }

        protected Moving() { Unloaded += delegate { Stand(); Now = from = to; }; }
    }

    /// <summary>The plate of one app. It is bare steel until the app is here, and fills with its colour while it comes.</summary>
    public sealed class Badge : Moving
    {
        public static readonly DependencyProperty ItemProperty = DependencyProperty.Register("Item", typeof(Item), typeof(Badge), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (o, a) => ((Badge)o).Set()));
        public static readonly DependencyProperty ShareProperty = DependencyProperty.Register("Share", typeof(double), typeof(Badge), new FrameworkPropertyMetadata(0.0, (o, a) => ((Badge)o).Go((double)a.NewValue, false)));
        public Item Item { get { return (Item)GetValue(ItemProperty); } set { SetValue(ItemProperty, value); } }
        public double Share { get { return (double)GetValue(ShareProperty); } set { SetValue(ShareProperty, value); } }

        Brush colour, ink;
        Geometry sign;

        void Set() { colour = Paint.B(Item.Color); ink = Paint.B(Item.Ink); sign = Paint.Sign(Item); Go(Share, true); }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight;
            if (Item == null || w < 8 || h < 8) return;
            Geometry plate = Paint.Cut(new Rect(0, 0, w, h), w * .2);
            double level = h * (1 - Math.Max(0, Math.Min(1, Now)));
            d.PushClip(plate);
            Layer(d, new Rect(0, 0, w, level), Paint.Line, colour, w);
            Layer(d, new Rect(0, level, w, h - level), colour, ink, w);
            d.Pop();
        }

        void Layer(DrawingContext d, Rect part, Brush back, Brush front, double w)
        {
            if (part.Height <= 0) return;
            d.PushClip(new RectangleGeometry(part));
            d.DrawRectangle(back, null, part);
            if (sign != null)
            {
                d.PushTransform(new ScaleTransform(w / 240, w / 240)); // the field of the sign, without its edge of 8
                d.PushTransform(new TranslateTransform(-8, -8));
                d.DrawGeometry(front, null, sign);
                d.Pop(); d.Pop();
            }
            d.Pop();
        }
    }

    /// <summary>The rank: a chevron of armour for each app, in its colour once it is here. The more you have, the higher the rank.
    /// A calm wave of colour climbs through them, and runs along the pieces of each one from the middle to the ends.</summary>
    public sealed class Rank : FrameworkElement
    {
        static readonly Color Back = Paint.C("#0D1115"), Grey = Paint.C("#808080"), Bare = Paint.C("#5A6875");
        const double Round = 4.2; // seconds from one wave to the next
        IList<Ship> ships = new Ship[0];
        string shown = "";
        readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        readonly Stopwatch clock = new Stopwatch(); // stands while nothing moves, so that the wave goes on where it stopped
        bool still;

        public Rank()
        {
            beat.Tick += delegate { InvalidateVisual(); };
            IsVisibleChanged += delegate { Set(); };
        }

        public void Show(IList<Ship> all)
        {
            string now = string.Join(" ", all.Select(s => s.Item.Color + (s.Here != null)));
            if (now == shown) return;
            shown = now; ships = all;
            InvalidateVisual();
        }

        /// <summary>While nobody sees it, nothing moves.</summary>
        public bool Still { set { if (still == value) return; still = value; Set(); } }

        void Set()
        {
            bool move = IsVisible && !still && SystemParameters.ClientAreaAnimation;
            if (move == beat.IsEnabled) return;
            if (move) { clock.Start(); beat.Start(); } else { beat.Stop(); clock.Stop(); }
        }

        readonly Dictionary<string, Geometry> signs = new Dictionary<string, Geometry>();
        Geometry Sign(Item i)
        {
            Geometry g;
            if (!signs.TryGetValue(i.Sign, out g)) signs[i.Sign] = g = Paint.Sign(i);
            return g;
        }

        static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }

        static void Band(DrawingContext d, Brush b, double x, double y, double slope, int side, double from, double to, double thick)
        {
            // a piece of one side: its ends stand upright, its long edges follow the slope
            d.DrawGeometry(b, null, Paint.Poly(x + side * from, y + from * slope, x + side * to, y + to * slope, x + side * to, y + to * slope + thick, x + side * from, y + from * slope + thick));
        }

        static void Edge(DrawingContext d, Color c, double wide, double x, double y, double slope, int side, double from, double to)
        {
            Pen p = new Pen(Paint.B(c), wide); p.Freeze();
            d.DrawLine(p, new Point(x + side * from, y + from * slope), new Point(x + side * to, y + to * slope));
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight;
            int n = ships.Count;
            if (n == 0 || w < 40 || h < 60) return;
            const double slope = .36;
            double half = Math.Min(w / 2, 156) - 2, rise = half * slope, x = half + 2, time = .9 + clock.Elapsed.TotalSeconds, turn = 2 * Math.PI;
            double step = Math.Min(92, (h - rise - 14) / (n - .36)), thick = step * .64, first = h - rise - thick - 8, key = Math.Min(24, thick * .52); // the top of the lowest one

            const int cells = 9;
            for (int row = 0; row < n; row++)
            {
                Ship s = ships[row]; // the first app is at the bottom, as the first chevron of a soldier
                bool here = s.Here != null;
                Color c = here ? Mix(Paint.C(s.Item.Color), Grey, .1) : Bare;
                double y = first - step * row, tail = half - 13;
                foreach (int side in new[] { -1, 1 })
                {
                    double face = side < 0 ? 1 : .74; // one side turns away from the light: that gives the fold in the middle
                    Band(d, Paint.B(Mix(Back, c, .15 * face)), x, y, slope, side, 0, tail, thick);
                    double wide = (tail - 5 - key) / cells;
                    for (int i = 0; i < cells; i++)
                    {
                        double at = (i + .5) / cells, wave = Math.Pow(.5 + .5 * Math.Cos(((double)row / n + at * .42 - time / Round) * turn), 1.9);
                        double from = key + 2.5 + i * wide, to = from + wide - 2.6;
                        if (!here) { Band(d, Paint.B(Mix(Back, c, (.2 + .14 * wave) * face)), x, y + 4, slope, side, from, to, thick - 8); continue; }
                        Band(d, Paint.B(Mix(Back, c, (.27 + .45 * wave) * face)), x, y + 4, slope, side, from, to, thick - 8);
                        Band(d, Paint.B(Mix(Back, c, (.4 + .5 * wave) * face)), x, y + 4, slope, side, from, to, 2.2); // the lit rim of each piece
                    }
                    double end = Math.Pow(.5 + .5 * Math.Cos(((double)row / n + .46 - time / Round) * turn), 1.9);
                    Band(d, Paint.B(Mix(Back, c, (.24 + .4 * end) * face)), x, y, slope, side, tail + 4, tail + 7, thick); // two bars close each side
                    Band(d, Paint.B(Mix(Back, c, (.18 + .3 * end) * face)), x, y, slope, side, tail + 10, tail + 12, thick);
                    double first0 = Math.Pow(.5 + .5 * Math.Cos(((double)row / n - time / Round) * turn), 1.9); // the wave starts here, at the sign
                    Band(d, Paint.B(Mix(Back, c, (here ? .5 + .32 * first0 : .22 + .1 * first0) * (side < 0 ? 1 : .9))), x, y, slope, side, 0, key - 1, thick);
                    Edge(d, Mix(Back, c, (here ? .62 : .34) * face), 1.1, x, y, slope, side, key, tail);
                    // below it a thin line, and on that a spark of colour that runs outwards with the wave
                    Edge(d, Mix(Back, c, .2 * face), 1, x, y + thick + 5, slope, side, 0, half);
                    double run = (time / Round - (double)row / n) % 1; if (run < 0) run += 1;
                    double head = run / .5 * (half + 34);
                    if (here && head < half + 34) Edge(d, Mix(Back, c, .78 * face), 1.6, x, y + thick + 5, slope, side, Math.Max(0, head - 34), Math.Min(half, head));
                }
                Geometry sign = Sign(s.Item);
                if (sign == null) continue;
                double size = key * 1.62; // whose chevron it is
                d.PushTransform(new TranslateTransform(x - size / 2, y + thick / 2 - size / 2 + key * slope * .5));
                d.PushTransform(new ScaleTransform(size / 256, size / 256));
                d.DrawGeometry(Paint.B(here ? Paint.C(s.Item.Ink) : Mix(Back, Bare, .7)), null, sign);
                d.Pop(); d.Pop();
            }
        }
    }
}
