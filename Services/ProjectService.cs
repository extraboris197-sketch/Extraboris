using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Electric2D.Controls;
using Electric2D.Models;

namespace Electric2D.Services
{
    /// <summary>Сохранение/загрузка проекта в JSON средствами
    /// System.Text.Json (входит в .NET, никаких NuGet-пакетов не
    /// требуется) — аналог core/project.py из Python-версии.</summary>
    public static class ProjectService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static void Save(SchemeCanvas canvas, string path, Dictionary<string, string> meta)
        {
            var symbols = canvas.Symbols.ToList();
            var indexOf = new Dictionary<SchemeSymbolVisual, int>();
            for (int i = 0; i < symbols.Count; i++) indexOf[symbols[i]] = i;

            var data = new ProjectFile { Meta = meta };
            foreach (var (name, visible) in canvas.Layers.ToList())
                data.Layers.Add(new LayerDto { Name = name, Visible = visible });
            foreach (var s in symbols)
            {
                data.Symbols.Add(new SymbolDto
                {
                    Key = s.Spec.Key,
                    X = Canvas.GetLeft(s),
                    Y = Canvas.GetTop(s),
                    Rotation = s.RotationAngle,
                    Designation = s.Designation,
                    Label = s.Label,
                    Article = s.Article,
                    Layer = s.Layer,
                });
            }
            foreach (var w in canvas.Wires)
            {
                data.Wires.Add(new WireDto
                {
                    StartSymbol = w.StartItem != null ? indexOf[w.StartItem!] : null,
                    StartIndex = w.StartIndex,
                    EndSymbol = w.EndItem != null ? indexOf[w.EndItem!] : null,
                    EndIndex = w.EndIndex,
                    Waypoints = w.Waypoints.Select(p => new[] { p.X, p.Y }).ToList(),
                    Kind = w.Kind.ToString(),
                    Label = w.WireLabel,
                    Layer = w.Layer,
                });
            }

            var json = JsonSerializer.Serialize(data, JsonOptions);
            System.IO.File.WriteAllText(path, json, System.Text.Encoding.UTF8);
        }

        public static Dictionary<string, string> Load(SchemeCanvas canvas, string path)
        {
            var json = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8);
            var data = JsonSerializer.Deserialize<ProjectFile>(json, JsonOptions)
                       ?? new ProjectFile();

            canvas.ClearAll(resetLayers: false);
            canvas.Layers.FromList(data.Layers.Select(l => (l.Name, l.Visible)).ToList());

            var symbols = new List<SchemeSymbolVisual>();
            foreach (var sd in data.Symbols)
            {
                var visual = canvas.AddSymbol(sd.Key, new Point(sd.X, sd.Y), pushUndo: false);
                Canvas.SetLeft(visual, sd.X);
                Canvas.SetTop(visual, sd.Y);
                visual.RotationAngle = sd.Rotation;
                visual.Designation = sd.Designation;
                visual.Label = sd.Label;
                visual.Article = sd.Article;
                visual.Layer = string.IsNullOrEmpty(sd.Layer) ? LayerManager.DefaultLayer : sd.Layer;
                symbols.Add(visual);
            }

            foreach (var wd in data.Wires)
            {
                var start = wd.StartSymbol.HasValue ? symbols[wd.StartSymbol.Value] : null;
                var end = wd.EndSymbol.HasValue ? symbols[wd.EndSymbol.Value] : null;
                var wire = new Models.SchemeWireVisual
                {
                    StartItem = start,
                    StartIndex = wd.StartIndex,
                    EndItem = end,
                    EndIndex = wd.EndIndex,
                    Waypoints = wd.Waypoints.Select(p => new Point(p[0], p[1])).ToList(),
                    Kind = System.Enum.TryParse<WireKind>(wd.Kind, out var k) ? k : WireKind.Custom,
                    WireLabel = wd.Label,
                    Layer = string.IsNullOrEmpty(wd.Layer) ? LayerManager.DefaultLayer : wd.Layer,
                };
                canvas.AddWireDirect(wire, start, end);
            }

            canvas.ApplyLayerVisibility();
            canvas.InvalidateVisual();
            return data.Meta;
        }
    }
}
