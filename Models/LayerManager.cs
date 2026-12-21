using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace Electric2D.Models
{
    /// <summary>Один слой схемы: имя + видимость. Реализует
    /// INotifyPropertyChanged, чтобы чекбокс в панели слоёв (WPF-биндинг)
    /// сразу отражал программные изменения видимости, и наоборот.</summary>
    public class LayerInfo : INotifyPropertyChanged
    {
        private bool _visible = true;

        public string Name { get; set; }

        public bool Visible
        {
            get => _visible;
            set
            {
                if (_visible == value) return;
                _visible = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Visible)));
                VisibilityChanged?.Invoke();
            }
        }

        /// <summary>Срабатывает при изменении видимости — на него подписан
        /// LayerManager, чтобы пересчитать видимость элементов на холсте.</summary>
        public event Action? VisibilityChanged;
        public event PropertyChangedEventHandler? PropertyChanged;

        public LayerInfo(string name, bool visible = true)
        {
            Name = name;
            _visible = visible;
        }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Управление слоями схемы — аналог core/layers.py (LayerManager) из
    /// Python-версии. Разделяет силовую часть, освещение, слаботочные сети
    /// и подписи/примечания по отдельным слоям с независимой видимостью.
    /// "Основной" — слой по умолчанию, его нельзя удалить (аналогично
    /// DEFAULT_LAYERS[0] и защите в remove_layer() в Python-варианте).
    /// </summary>
    public class LayerManager
    {
        public const string DefaultLayer = "Основной";

        public static readonly string[] DefaultLayers =
        {
            "Основной", "Силовая часть", "Освещение", "Слаботочные сети", "Подписи и примечания"
        };

        public ObservableCollection<LayerInfo> Layers { get; } = new();

        /// <summary>Срабатывает при любом изменении состава или видимости
        /// слоёв — SchemeCanvas подписывается на него, чтобы пересчитать
        /// Visibility у символов/проводов.</summary>
        public event Action? Changed;

        public LayerManager()
        {
            foreach (var name in DefaultLayers)
                Layers.Add(MakeLayer(name, true));
        }

        private LayerInfo MakeLayer(string name, bool visible)
        {
            var layer = new LayerInfo(name, visible);
            layer.VisibilityChanged += () => Changed?.Invoke();
            return layer;
        }

        public bool AddLayer(string name)
        {
            name = name.Trim();
            if (string.IsNullOrEmpty(name)) return false;
            if (Layers.Any(l => l.Name == name)) return false;
            Layers.Add(MakeLayer(name, true));
            Changed?.Invoke();
            return true;
        }

        /// <summary>Удаляет слой. Возвращает false, если слой не найден или
        /// это защищённый слой "Основной".</summary>
        public bool RemoveLayer(string name)
        {
            if (name == DefaultLayer) return false;
            var layer = Layers.FirstOrDefault(l => l.Name == name);
            if (layer == null) return false;
            Layers.Remove(layer);
            Changed?.Invoke();
            return true;
        }

        public bool IsVisible(string name)
        {
            var layer = Layers.FirstOrDefault(l => l.Name == name);
            // Если элемент ссылается на слой, которого больше нет (например,
            // слой удалили после того, как в проект что-то сохранили на
            // старой версии) — показываем его, чтобы данные не "пропадали"
            // молча из вида.
            return layer?.Visible ?? true;
        }

        public void SetVisible(string name, bool visible)
        {
            var layer = Layers.FirstOrDefault(l => l.Name == name);
            if (layer != null) layer.Visible = visible;
        }

        public IEnumerable<string> Names => Layers.Select(l => l.Name);

        /// <summary>Снимок состояния слоёв для сохранения в проект.</summary>
        public List<(string Name, bool Visible)> ToList() =>
            Layers.Select(l => (l.Name, l.Visible)).ToList();

        /// <summary>Восстанавливает список слоёв из сохранённого проекта.
        /// Пустой список (новый проект или старый файл без слоёв) даёт
        /// стандартный набор слоёв.</summary>
        public void FromList(List<(string Name, bool Visible)> list)
        {
            Layers.Clear();
            if (list.Count == 0)
            {
                foreach (var name in DefaultLayers)
                    Layers.Add(MakeLayer(name, true));
                Changed?.Invoke();
                return;
            }
            foreach (var (name, visible) in list)
                Layers.Add(MakeLayer(name, visible));
            if (!Layers.Any(l => l.Name == DefaultLayer))
                Layers.Insert(0, MakeLayer(DefaultLayer, true));
            Changed?.Invoke();
        }
    }
}
