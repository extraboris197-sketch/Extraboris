using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Electric2D.Models
{
    /// <summary>
    /// Визуальный + модельный объект одного элемента схемы на холсте.
    /// Отрисовывается через переопределённый OnRender — аналог
    /// SymbolItem.paint() в Python-версии (ui/items.py).
    /// </summary>
    public class SchemeSymbolVisual : FrameworkElement
    {
        public const double Pad = 16;

        public SymbolSpec Spec { get; }
        public string Designation { get; set; } = "";
        public string Label { get; set; } = "";
        public string Article { get; set; } = "";
        public string Layer { get; set; } = LayerManager.DefaultLayer;
        public bool IsSelected { get; set; }

        public readonly List<SchemeWireVisual> ConnectedWires = new();

        public SchemeSymbolVisual(SymbolSpec spec)
        {
            Spec = spec;
            Width = spec.Width + 2 * Pad;
            Height = spec.Height + 2 * Pad;
            Focusable = false;
            SnapsToDevicePixels = true;
        }

        /// <summary>Точки подключения в координатах холста (с учётом позиции
        /// и поворота элемента).</summary>
        public Point[] TerminalsOnCanvas()
        {
            var left = Canvas_Left();
            var top = Canvas_Top();
            var angle = RotationAngle;
            var cx = left + Width / 2;
            var cy = top + Height / 2;
            var result = new Point[Spec.Terminals.Length];
            for (int i = 0; i < Spec.Terminals.Length; i++)
            {
                var local = Spec.Terminals[i];
                var px = left + Pad + local.X;
                var py = top + Pad + local.Y;
                result[i] = RotatePoint(new Point(px, py), new Point(cx, cy), angle);
            }
            return result;
        }

        private static Point RotatePoint(Point p, Point center, double angleDeg)
        {
            if (angleDeg == 0) return p;
            double rad = angleDeg * Math.PI / 180.0;
            double dx = p.X - center.X;
            double dy = p.Y - center.Y;
            double cos = Math.Cos(rad), sin = Math.Sin(rad);
            return new Point(center.X + dx * cos - dy * sin, center.Y + dx * sin + dy * cos);
        }

        public double RotationAngle
        {
            get => (RenderTransform as RotateTransform)?.Angle ?? 0;
            set
            {
                RenderTransformOrigin = new Point(0.5, 0.5);
                RenderTransform = new RotateTransform(value);
                NotifyWiresChanged();
            }
        }

        private double Canvas_Left() => double.IsNaN(System.Windows.Controls.Canvas.GetLeft(this)) ? 0 : System.Windows.Controls.Canvas.GetLeft(this);
        private double Canvas_Top() => double.IsNaN(System.Windows.Controls.Canvas.GetTop(this)) ? 0 : System.Windows.Controls.Canvas.GetTop(this);

        public void NotifyWiresChanged()
        {
            foreach (var w in ConnectedWires)
                w.RefreshGeometry();
        }

        protected override void OnRender(DrawingContext dc)
        {
            // Сама форма УГО всегда рисуется стандартным чёрным пером
            // (через Spec.Draw → общий LinePen в SymbolCatalog); при
            // выделении элемента это дополнительно показывается синей
            // пунктирной рамкой ниже — этого достаточно для обратной связи
            // и не требует передавать перо внутрь делегата отрисовки.
            dc.PushTransform(new TranslateTransform(Pad, Pad));
            Spec.Draw(dc, Spec.Width, Spec.Height);
            dc.Pop();

            // точки подключения
            foreach (var t in Spec.Terminals)
                dc.DrawEllipse(Brushes.SeaGreen, null, new Point(t.X + Pad, t.Y + Pad), 3, 3);

            // подпись
            var text = Designation;
            if (!string.IsNullOrEmpty(Label)) text += "  " + Label;
            if (!string.IsNullOrEmpty(text))
            {
                var ft = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Black, 1.0);
                dc.DrawText(ft, new Point(Pad - 6, Pad - 18));
            }

            if (IsSelected)
            {
                var dashPen = new Pen(Brushes.RoyalBlue, 1) { DashStyle = DashStyles.Dash };
                dc.DrawRectangle(null, dashPen, new Rect(2, 2, Width - 4, Height - 4));
            }
        }
    }
}
