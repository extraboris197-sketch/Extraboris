using System.Collections.Generic;

namespace Electric2D.Models
{
    /// <summary>DTO-модели для сохранения/загрузки проекта в JSON
    /// (System.Text.Json, без внешних пакетов). Формат совместим по духу
    /// с .e2d.json из Python-версии, но является отдельным форматом
    /// (файлы между версиями не взаимозаменяемы).</summary>
    public class ProjectFile
    {
        public string Format { get; set; } = "electric2d-wpf";
        public int Version { get; set; } = 1;
        public Dictionary<string, string> Meta { get; set; } = new();
        public List<LayerDto> Layers { get; set; } = new();
        public List<SymbolDto> Symbols { get; set; } = new();
        public List<WireDto> Wires { get; set; } = new();
    }

    public class LayerDto
    {
        public string Name { get; set; } = "";
        public bool Visible { get; set; } = true;
    }

    public class SymbolDto
    {
        public string Key { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
        public double Rotation { get; set; }
        public string Designation { get; set; } = "";
        public string Label { get; set; } = "";
        public string Article { get; set; } = "";
        public string Layer { get; set; } = "Основной";
    }

    public class WireDto
    {
        public int? StartSymbol { get; set; }
        public int StartIndex { get; set; }
        public int? EndSymbol { get; set; }
        public int EndIndex { get; set; }
        public List<double[]> Waypoints { get; set; } = new();
        public string Kind { get; set; } = "Custom";
        public string Label { get; set; } = "";
        public string Layer { get; set; } = "Основной";
    }
}
