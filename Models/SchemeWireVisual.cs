using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Electric2D.Models
{
    public enum WireKind { L, N, PE, Custom }

    public static class WireKindInfo
    {
        public static (string Title, Color Color) Get(WireKind kind) => kind switch
        {
            WireKind.L => ("Фаза (L)", Color.FromRgb(0xd9, 0x2d, 0x20)),
            WireKind.N => ("Рабочий ноль (N)", Color.FromRgb(0x15, 0x70, 0xef)),
            WireKind.PE => ("Защитный ноль (PE)", Color.FromRgb(0x16, 0xa3, 0x4a)),
            _ => ("Произвольный", Color.FromRgb(0x1f, 0x29, 0x37)),
        };
    }

    /// <summary>
    /// Проводник между двумя точками подключения символов (с
    /// промежуточными точками-изломами). Аналог WireItem в Python-версии.
    /// Рисуется вручную через OnRender по списку точек в координатах
    /// холста, т.к. в отличие от символов его геометрия пересчитывается
    /// при каждом перемещении подключённого элемента.
    /// </summary>
    public class SchemeWireVisual : FrameworkElement
    {
        public SchemeSymbolVisual? StartItem;
        public int StartIndex;
        public SchemeSymbolVisual? EndItem;
        public int EndIndex;
        public List<Point> Waypoints = new();

        public WireKind Kind { get; set; } = WireKind.Custom;
        public string WireLabel { get; set; } = "";
        public string Layer { get; set; } = LayerManager.DefaultLayer;
        public bool IsSelected { get; set; }

        private Point[] _points = Array.Empty<Point>();

        public SchemeWireVisual()
        {
            Focusable = false;
            IsHitTestVisible = true;
        }

        public Point StartPoint() => StartItem != null
            ? StartItem.TerminalsOnCanvas()[StartIndex]
            : (Waypoints.Count > 0 ? Waypoints[0] : new Point());

        public Point EndPoint() => EndItem != null
            ? EndItem.TerminalsOnCanvas()[EndIndex]
            : (Waypoints.Count > 0 ? Waypoints[^1] : new Point());

        public void RefreshGeometry()
        {
            var pts = new List<Point> { StartPoint() };
            pts.AddRange(Waypoints);
            if (EndItem != null || Waypoints.Count == 0)
                pts.Add(EndPoint());
            _points = pts.ToArray();

            if (_points.Length == 0) return;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var p in _points)
            {
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
            }
            const double m = 6;
            System.Windows.Controls.Canvas.SetLeft(this, minX - m);
            System.Windows.Controls.Canvas.SetTop(this, minY - m);
            Width = Math.Max(maxX - minX + 2 * m, 1);
            Height = Math.Max(maxY - minY + 2 * m, 1);
            InvalidateVisual();
        }

        /// <summary>Переводит абсолютные (канвасные) точки в локальные
        /// координаты этого элемента (т.к. Canvas.Left/Top для него
        /// смещены к границе bounding box).</summary>
        private Point ToLocal(Point p) => new(
            p.X - System.Windows.Controls.Canvas.GetLeft(this),
            p.Y - System.Windows.Controls.Canvas.GetTop(this));

        protected override void OnRender(DrawingContext dc)
        {
            if (_points.Length < 2) return;
            var (_, color) = WireKindInfo.Get(Kind);
            var brush = new SolidColorBrush(color);
            var pen = new Pen(IsSelected ? Brushes.RoyalBlue : brush, IsSelected ? 2.6 : 2);

            for (int i = 0; i < _points.Length - 1; i++)
                dc.DrawLine(pen, ToLocal(_points[i]), ToLocal(_points[i + 1]));

            if (!string.IsNullOrEmpty(WireLabel))
            {
                var mid = ToLocal(_points[_points.Length / 2]);
                var ft = new FormattedText(WireLabel, System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, Brushes.Black, 1.0);
                dc.DrawText(ft, new Point(mid.X + 4, mid.Y - 14));
            }
        }

        /// <summary>Проверка попадания точки (в координатах холста) рядом
        /// с линией провода — используется для выбора кликом.</summary>
        public bool HitTestCanvasPoint(Point canvasPoint, double tolerance = 5)
        {
            for (int i = 0; i < _points.Length - 1; i++)
            {
                if (DistanceToSegment(canvasPoint, _points[i], _points[i + 1]) <= tolerance)
                    return true;
            }
            return false;
        }

        private static double DistanceToSegment(Point p, Point a, Point b)
        {
            var ab = new Vector(b.X - a.X, b.Y - a.Y);
            var ap = new Vector(p.X - a.X, p.Y - a.Y);
            double lenSq = ab.LengthSquared;
            double t = lenSq == 0 ? 0 : Math.Clamp((ap.X * ab.X + ap.Y * ab.Y) / lenSq, 0, 1);
            var proj = new Point(a.X + ab.X * t, a.Y + ab.Y * t);
            return (p - proj).Length;
        }
    }
}
