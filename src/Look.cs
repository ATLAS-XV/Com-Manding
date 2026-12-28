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

    /// <summary>The rank: a chevron for each app, in its colour once it is here. The more you have, the higher the rank.</summary>
    public sealed class Rank : FrameworkElement
    {
        IList<Ship> ships = new Ship[0];
        string shown = "";

        public void Show(IList<Ship> all)
        {
            string now = string.Join(" ", all.Select(s => s.Item.Color + (s.Here != null)));
            if (now == shown) return;
            shown = now; ships = all;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight;
            int n = ships.Count;
            if (n == 0 || w < 40 || h < 40) return;
            // each one is as wide as the column, unless there are too many for the height
            double thick = Math.Min(38, h / (n * 1.36 + 1.7)), rise = thick * 1.75, step = thick * 1.36, half = Math.Min(w / 2, thick * 4), x = half, y = h - (step * (n - 1) + rise + thick);
            for (int i = 0; i < n; i++)
            {
                double top = y + step * i; // the first app is at the bottom, as the first chevron of a soldier
                Ship s = ships[n - 1 - i];
                Geometry g = Paint.Poly(x, top, x + half, top + rise, x + half, top + rise + thick, x, top + thick, x - half, top + rise + thick, x - half, top + rise);
                if (s.Here != null) d.DrawGeometry(Paint.B(s.Item.Color), null, g); else d.DrawGeometry(Paint.Steel, null, g);
            }
        }
    }
}
