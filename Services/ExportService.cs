using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Xps;
using System.Windows.Xps.Packaging;
using Electric2D.Controls;

namespace Electric2D.Services
{
    /// <summary>
    /// Экспорт схемы. Все варианты здесь используют только встроенные в
    /// .NET/WPF возможности (System.Text.Json уже не нужен тут, но XPS —
    /// через ReachFramework/System.Printing, подключены в .csproj) — без
    /// внешних NuGet-пакетов, чтобы сборка не зависела от доступности
    /// NuGet на машине, где собирается .exe.
    ///
    /// Прямого экспорта в PDF без сторонних библиотек в .NET нет. Рабочий
    /// путь без NuGet: экспорт в XPS (родной формат печати Windows) —
    /// далее сам Windows открывает .xps через "Средство просмотра XPS" и
    /// позволяет "напечатать" его в PDF через системный принтер
    /// "Microsoft Print to PDF" (входит в Windows 10/11 из коробки). Это
    /// честный, не сломанный путь к PDF, в отличие от попытки писать PDF
    /// руками. Если нужен прямой экспорт в PDF одной кнопкой — для этого
    /// потребуется подключить NuGet-пакет (например, PdfSharp или
    /// QuestPDF) следующим шагом.
    /// </summary>
    public static class ExportService
    {
        private static Rect ContentBounds(SchemeCanvas canvas, double margin = 20)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            bool any = false;
            foreach (var s in canvas.Symbols)
            {
                var left = Canvas.GetLeft(s);
                var top = Canvas.GetTop(s);
                minX = Math.Min(minX, left); minY = Math.Min(minY, top);
                maxX = Math.Max(maxX, left + s.Width); maxY = Math.Max(maxY, top + s.Height);
                any = true;
            }
            foreach (var w in canvas.Wires)
            {
                var left = Canvas.GetLeft(w);
                var top = Canvas.GetTop(w);
                if (double.IsNaN(left) || double.IsNaN(top)) continue;
                minX = Math.Min(minX, left); minY = Math.Min(minY, top);
                maxX = Math.Max(maxX, left + w.Width); maxY = Math.Max(maxY, top + w.Height);
                any = true;
            }
            if (!any) return new Rect(0, 0, 400, 300);
            return new Rect(minX - margin, minY - margin,
                maxX - minX + 2 * margin, maxY - minY + 2 * margin);
        }

        public static void ExportPng(SchemeCanvas canvas, string path, double scale = 3)
        {
            var bounds = ContentBounds(canvas);
            int w = Math.Max((int)(bounds.Width * scale), 1);
            int h = Math.Max((int)(bounds.Height * scale), 1);

            var bitmap = new RenderTargetBitmap(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32);

            var scaledVisual = new DrawingVisual();
            using (var dc = scaledVisual.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, bounds.Width, bounds.Height));
                var brush = new VisualBrush(canvas) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = bounds };
                dc.DrawRectangle(brush, null, new Rect(0, 0, bounds.Width, bounds.Height));
                dc.Pop();
            }
            bitmap.Render(scaledVisual);

            using var fs = new FileStream(path, FileMode.Create);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            encoder.Save(fs);
        }

        public static void ExportXps(SchemeCanvas canvas, string path)
        {
            var bounds = ContentBounds(canvas);
            if (File.Exists(path)) File.Delete(path);

            using var doc = new XpsDocument(path, FileAccess.ReadWrite);
            var writer = XpsDocument.CreateXpsDocumentWriter(doc);

            var page = new FixedPage { Width = bounds.Width, Height = bounds.Height };
            var container = new Border { Width = bounds.Width, Height = bounds.Height, Background = Brushes.White };
            var brushVisual = new Rectangle
            {
                Width = bounds.Width,
                Height = bounds.Height,
                Fill = new VisualBrush(canvas) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = bounds },
            };
            container.Child = brushVisual;
            page.Children.Add(container);
            page.Measure(new Size(bounds.Width, bounds.Height));
            page.Arrange(new Rect(0, 0, bounds.Width, bounds.Height));
            page.UpdateLayout();

            writer.Write(page);
        }

        public static bool Print(SchemeCanvas canvas, Window owner)
        {
            var dlg = new System.Windows.Controls.PrintDialog();
            if (dlg.ShowDialog() != true) return false;

            var bounds = ContentBounds(canvas);
            var scale = Math.Min(
                dlg.PrintableAreaWidth / bounds.Width,
                dlg.PrintableAreaHeight / bounds.Height);

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(scale, scale));
                var brush = new VisualBrush(canvas) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = bounds };
                dc.DrawRectangle(brush, null, new Rect(0, 0, bounds.Width, bounds.Height));
                dc.Pop();
            }
            dlg.PrintVisual(visual, "Electric2D — схема");
            return true;
        }
    }
}
