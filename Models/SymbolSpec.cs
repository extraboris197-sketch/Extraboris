using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Electric2D.Models
{
    /// <summary>
    /// Описание одного условного графического обозначения (УГО):
    /// ключ, заголовок для палитры, префикс для автонумерации (R, SA, EL...),
    /// размер в device-independent пикселях, точки подключения в локальных
    /// координатах (0..Width, 0..Height) и делегат отрисовки.
    ///
    /// Чтобы добавить новый символ — допишите DrawAction и одну запись в
    /// SymbolCatalog.All ниже. Это прямой аналог core/symbol_defs.py из
    /// Python-версии прототипа.
    /// </summary>
    public sealed class SymbolSpec
    {
        public required string Key { get; init; }
        public required string Title { get; init; }
        public required string Prefix { get; init; }
        public double Width { get; init; }
        public double Height { get; init; }
        public required Point[] Terminals { get; init; }
        public required Action<DrawingContext, double, double> Draw { get; init; }
    }

    public static class SymbolCatalog
    {
        private static readonly Pen LinePen = new(Brushes.Black, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        private static void Resistor(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(0, h / 2), new Point(w * 0.2, h / 2));
            dc.DrawRectangle(null, LinePen, new Rect(w * 0.2, h * 0.3, w * 0.6, h * 0.4));
            dc.DrawLine(LinePen, new Point(w * 0.8, h / 2), new Point(w, h / 2));
        }

        private static void Switch(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(0, h / 2), new Point(w * 0.3, h / 2));
            dc.DrawEllipse(Brushes.Black, null, new Point(w * 0.32, h / 2), 1.6, 1.6);
            dc.DrawEllipse(Brushes.Black, null, new Point(w * 0.68, h / 2), 1.6, 1.6);
            dc.DrawLine(LinePen, new Point(w * 0.35, h / 2), new Point(w * 0.75, h * 0.18));
            dc.DrawLine(LinePen, new Point(w * 0.7, h / 2), new Point(w, h / 2));
        }

        private static void Button(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(0, h / 2), new Point(w * 0.35, h / 2));
            dc.DrawLine(LinePen, new Point(w * 0.35, h * 0.25), new Point(w * 0.35, h * 0.75));
            dc.DrawLine(LinePen, new Point(w * 0.65, h * 0.25), new Point(w * 0.65, h * 0.75));
            dc.DrawLine(LinePen, new Point(w * 0.5, h * 0.25), new Point(w * 0.5, h * 0.05));
            dc.DrawLine(LinePen, new Point(w * 0.65, h / 2), new Point(w, h / 2));
        }

        private static void Lamp(DrawingContext dc, double w, double h)
        {
            double r = Math.Min(w, h) * 0.4;
            var c = new Point(w / 2, h / 2);
            dc.DrawLine(LinePen, new Point(0, h / 2), new Point(w / 2 - r, h / 2));
            dc.DrawEllipse(null, LinePen, c, r, r);
            dc.DrawLine(LinePen, new Point(c.X - r * 0.7, c.Y - r * 0.7), new Point(c.X + r * 0.7, c.Y + r * 0.7));
            dc.DrawLine(LinePen, new Point(c.X - r * 0.7, c.Y + r * 0.7), new Point(c.X + r * 0.7, c.Y - r * 0.7));
            dc.DrawLine(LinePen, new Point(w / 2 + r, h / 2), new Point(w, h / 2));
        }

        private static void Socket(DrawingContext dc, double w, double h)
        {
            double r = Math.Min(w, h) * 0.35;
            var c = new Point(w / 2, h / 2);
            dc.DrawEllipse(null, LinePen, c, r, r);
            dc.DrawLine(LinePen, new Point(c.X - r * 0.45, c.Y - r * 0.5), new Point(c.X - r * 0.45, c.Y + r * 0.5));
            dc.DrawLine(LinePen, new Point(c.X + r * 0.45, c.Y - r * 0.5), new Point(c.X + r * 0.45, c.Y + r * 0.5));
            dc.DrawLine(LinePen, new Point(w / 2, h), new Point(w / 2, h * 0.8 + r));
        }

        private static void Breaker(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(w / 2, 0), new Point(w / 2, h * 0.2));
            dc.DrawRectangle(null, LinePen, new Rect(w * 0.25, h * 0.2, w * 0.5, h * 0.6));
            dc.DrawLine(LinePen, new Point(w * 0.3, h * 0.75), new Point(w * 0.7, h * 0.25));
            dc.DrawLine(LinePen, new Point(w / 2, h * 0.8), new Point(w / 2, h));
        }

        private static void Fuse(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(0, h / 2), new Point(w * 0.2, h / 2));
            dc.DrawRectangle(null, LinePen, new Rect(w * 0.2, h * 0.35, w * 0.6, h * 0.3));
            dc.DrawLine(LinePen, new Point(w * 0.2, h / 2), new Point(w * 0.8, h / 2));
            dc.DrawLine(LinePen, new Point(w * 0.8, h / 2), new Point(w, h / 2));
        }

        private static void Motor(DrawingContext dc, double w, double h)
        {
            double r = Math.Min(w, h) * 0.42;
            var c = new Point(w / 2, h / 2);
            dc.DrawLine(LinePen, new Point(w / 2, 0), new Point(w / 2, h / 2 - r));
            dc.DrawEllipse(null, LinePen, c, r, r);
            var text = new FormattedText("M", System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), r, Brushes.Black, 1.0);
            dc.DrawText(text, new Point(c.X - text.Width / 2, c.Y - text.Height / 2));
            dc.DrawLine(LinePen, new Point(w / 2, h / 2 + r), new Point(w / 2, h));
        }

        private static void Coil(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(0, h / 2), new Point(w * 0.15, h / 2));
            dc.DrawRectangle(null, LinePen, new Rect(w * 0.15, h * 0.25, w * 0.7, h * 0.5));
            dc.DrawLine(LinePen, new Point(w * 0.85, h / 2), new Point(w, h / 2));
        }

        private static void Ground(DrawingContext dc, double w, double h)
        {
            dc.DrawLine(LinePen, new Point(w / 2, 0), new Point(w / 2, h * 0.45));
            dc.DrawLine(LinePen, new Point(w * 0.15, h * 0.45), new Point(w * 0.85, h * 0.45));
            dc.DrawLine(LinePen, new Point(w * 0.28, h * 0.65), new Point(w * 0.72, h * 0.65));
            dc.DrawLine(LinePen, new Point(w * 0.40, h * 0.85), new Point(w * 0.60, h * 0.85));
        }

        private static void Terminal(DrawingContext dc, double w, double h)
        {
            dc.DrawEllipse(null, LinePen, new Point(w / 2, h / 2), w * 0.3, w * 0.3);
        }

        public static readonly IReadOnlyList<SymbolSpec> All = new List<SymbolSpec>
        {
            new() { Key = "resistor", Title = "Резистор", Prefix = "R", Width = 60, Height = 24,
                    Terminals = new[] { new Point(0, 12), new Point(60, 12) }, Draw = Resistor },
            new() { Key = "switch", Title = "Выключатель", Prefix = "SA", Width = 60, Height = 24,
                    Terminals = new[] { new Point(0, 12), new Point(60, 12) }, Draw = Switch },
            new() { Key = "button", Title = "Кнопка", Prefix = "SB", Width = 60, Height = 24,
                    Terminals = new[] { new Point(0, 12), new Point(60, 12) }, Draw = Button },
            new() { Key = "lamp", Title = "Лампа / светильник", Prefix = "EL", Width = 48, Height = 48,
                    Terminals = new[] { new Point(0, 24), new Point(48, 24) }, Draw = Lamp },
            new() { Key = "socket", Title = "Розетка", Prefix = "XS", Width = 40, Height = 56,
                    Terminals = new[] { new Point(20, 56) }, Draw = Socket },
            new() { Key = "breaker", Title = "Автоматический выключатель", Prefix = "QF", Width = 40, Height = 60,
                    Terminals = new[] { new Point(20, 0), new Point(20, 60) }, Draw = Breaker },
            new() { Key = "fuse", Title = "Предохранитель", Prefix = "FU", Width = 60, Height = 24,
                    Terminals = new[] { new Point(0, 12), new Point(60, 12) }, Draw = Fuse },
            new() { Key = "motor", Title = "Электродвигатель", Prefix = "M", Width = 56, Height = 72,
                    Terminals = new[] { new Point(28, 0), new Point(28, 72) }, Draw = Motor },
            new() { Key = "coil", Title = "Катушка реле/контактора", Prefix = "KM", Width = 60, Height = 30,
                    Terminals = new[] { new Point(0, 15), new Point(60, 15) }, Draw = Coil },
            new() { Key = "ground", Title = "Заземление", Prefix = "GND", Width = 40, Height = 40,
                    Terminals = new[] { new Point(20, 0) }, Draw = Ground },
            new() { Key = "terminal", Title = "Клемма / узел", Prefix = "X", Width = 16, Height = 16,
                    Terminals = new[] { new Point(8, 8) }, Draw = Terminal },
        };

        private static readonly Dictionary<string, SymbolSpec> ByKey = BuildIndex();

        private static Dictionary<string, SymbolSpec> BuildIndex()
        {
            var dict = new Dictionary<string, SymbolSpec>();
            foreach (var s in All) dict[s.Key] = s;
            return dict;
        }

        public static SymbolSpec Get(string key) => ByKey[key];
    }
}
