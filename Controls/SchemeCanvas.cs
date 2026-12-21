using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Electric2D.Models;
using Electric2D.Services;

namespace Electric2D.Controls
{
    public enum CanvasMode { Select, Wire }

    /// <summary>
    /// Холст схемы: сетка с привязкой, добавление символов, перемещение
    /// с поддержкой Undo, трассировка проводов по кликам на точки
    /// подключения. Аналог ui/canvas.py (SchemeScene + SchemeView).
    /// </summary>
    public class SchemeCanvas : Canvas
    {
        public const double Grid = 20;
        public const double SnapRadius = 14;

        public CanvasMode Mode { get; private set; } = CanvasMode.Select;
        public UndoService Undo { get; } = new();
        public LayerManager Layers { get; } = new();

        public event Action<object?>? SelectionChanged;
        public event Action<string>? StatusChanged;
        public event Action? SceneChanged;

        private readonly List<SchemeSymbolVisual> _symbols = new();
        private readonly List<SchemeWireVisual> _wires = new();

        private SchemeSymbolVisual? _dragItem;
        private Point _dragStartMouse;
        private Point _dragStartItemPos;
        private bool _dragMoved;

        private readonly List<Point> _wirePoints = new();
        private SchemeSymbolVisual? _wireStartItem;
        private int _wireStartIndex;

        public object? Selected { get; private set; }

        public SchemeCanvas()
        {
            Background = Brushes.White;
            ClipToBounds = true;
            Focusable = true;
            Width = 4000;
            Height = 3000;
            Layers.Changed += ApplyLayerVisibility;
        }

        /// <summary>Пересчитывает видимость всех символов и проводов по
        /// текущему состоянию слоёв. Вызывается при переключении видимости
        /// слоя в панели слоёв, при добавлении/загрузке элементов и при
        /// смене слоя у конкретного элемента через панель свойств. Скрытие
        /// через Visibility.Collapsed также автоматически убирает элемент
        /// из хит-тестирования (клики/перетаскивание), так что отдельно
        /// блокировать взаимодействие со скрытыми элементами не требуется.</summary>
        public void ApplyLayerVisibility()
        {
            foreach (var s in _symbols)
                s.Visibility = Layers.IsVisible(s.Layer) ? Visibility.Visible : Visibility.Collapsed;
            foreach (var w in _wires)
                w.Visibility = Layers.IsVisible(w.Layer) ? Visibility.Visible : Visibility.Collapsed;
        }

        public IReadOnlyList<SchemeSymbolVisual> Symbols => _symbols;
        public IReadOnlyList<SchemeWireVisual> Wires => _wires;

        public static double Snap(double v) => Math.Round(v / Grid) * Grid;

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Background, null, new Rect(0, 0, Width, Height));
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(0xe5, 0xe7, 0xeb)), 0.6);
            for (double x = 0; x < Width; x += Grid)
                dc.DrawLine(pen, new Point(x, 0), new Point(x, Height));
            for (double y = 0; y < Height; y += Grid)
                dc.DrawLine(pen, new Point(0, y), new Point(Width, y));
        }

        public void SetMode(CanvasMode mode)
        {
            Mode = mode;
            _wirePoints.Clear();
            _wireStartItem = null;
            StatusChanged?.Invoke(mode == CanvasMode.Wire
                ? "Режим трассировки: кликните по точке подключения, затем ведите провод. Esc — отмена, двойной клик — завершить."
                : "Готово");
        }

        // ------------------------------------------------------------
        public string NextDesignation(string prefix)
        {
            var used = new HashSet<int>();
            foreach (var s in _symbols)
            {
                if (s.Designation.StartsWith(prefix) &&
                    int.TryParse(s.Designation.Substring(prefix.Length), out int n))
                    used.Add(n);
            }
            int i = 1;
            while (used.Contains(i)) i++;
            return prefix + i;
        }

        public SchemeSymbolVisual AddSymbol(string key, Point canvasPos, bool pushUndo = true)
        {
            var spec = SymbolCatalog.Get(key);
            var visual = new SchemeSymbolVisual(spec)
            {
                Designation = NextDesignation(spec.Prefix)
            };
            double left = Snap(canvasPos.X - visual.Width / 2);
            double top = Snap(canvasPos.Y - visual.Height / 2);

            void DoAdd()
            {
                SetLeft(visual, left);
                SetTop(visual, top);
                Children.Add(visual);
                _symbols.Add(visual);
                HookSymbolEvents(visual);
                visual.Visibility = Layers.IsVisible(visual.Layer) ? Visibility.Visible : Visibility.Collapsed;
                SceneChanged?.Invoke();
            }
            void UndoAdd()
            {
                Children.Remove(visual);
                _symbols.Remove(visual);
                SceneChanged?.Invoke();
            }

            if (pushUndo)
                Undo.Push(new DelegateCommand(DoAdd, UndoAdd, "Добавление элемента"));
            else
                DoAdd();
            return visual;
        }

        private void HookSymbolEvents(SchemeSymbolVisual visual)
        {
            visual.MouseLeftButtonDown += (s, e) => OnSymbolMouseDown(visual, e);
            visual.MouseMove += (s, e) => OnSymbolMouseMove(visual, e);
            visual.MouseLeftButtonUp += (s, e) => OnSymbolMouseUp(visual, e);
        }

        private void OnSymbolMouseDown(SchemeSymbolVisual visual, MouseButtonEventArgs e)
        {
            if (Mode == CanvasMode.Wire)
            {
                HandleWireClick(e.GetPosition(this));
                e.Handled = true;
                return;
            }
            Select(visual);
            _dragItem = visual;
            _dragMoved = false;
            _dragStartMouse = e.GetPosition(this);
            _dragStartItemPos = new Point(GetLeft(visual), GetTop(visual));
            visual.CaptureMouse();
            e.Handled = true;
        }

        private void OnSymbolMouseMove(SchemeSymbolVisual visual, MouseEventArgs e)
        {
            if (_dragItem != visual || e.LeftButton != MouseButtonState.Pressed) return;
            var pos = e.GetPosition(this);
            var dx = pos.X - _dragStartMouse.X;
            var dy = pos.Y - _dragStartMouse.Y;
            SetLeft(visual, _dragStartItemPos.X + dx);
            SetTop(visual, _dragStartItemPos.Y + dy);
            visual.NotifyWiresChanged();
            _dragMoved = true;
        }

        private void OnSymbolMouseUp(SchemeSymbolVisual visual, MouseButtonEventArgs e)
        {
            if (_dragItem != visual) return;
            visual.ReleaseMouseCapture();
            _dragItem = null;
            if (_dragMoved)
            {
                var newLeft = Snap(GetLeft(visual));
                var newTop = Snap(GetTop(visual));
                var oldLeft = _dragStartItemPos.X;
                var oldTop = _dragStartItemPos.Y;
                void Do() { SetLeft(visual, newLeft); SetTop(visual, newTop); visual.NotifyWiresChanged(); }
                void UndoMove() { SetLeft(visual, oldLeft); SetTop(visual, oldTop); visual.NotifyWiresChanged(); }
                Do();
                Undo.Push(new DelegateCommand(Do, UndoMove, "Перемещение"));
                SceneChanged?.Invoke();
            }
        }

        // ------------------------------------------------------------
        private void HandleWireClick(Point canvasPos)
        {
            var hit = NearestTerminal(canvasPos);
            if (_wirePoints.Count == 0)
            {
                if (hit != null)
                {
                    _wireStartItem = hit.Value.Item;
                    _wireStartIndex = hit.Value.Index;
                    _wirePoints.Add(hit.Value.Point);
                }
                return;
            }

            var point = hit?.Point ?? new Point(Snap(canvasPos.X), Snap(canvasPos.Y));
            _wirePoints.Add(point);
            if (hit != null)
                FinishWire(hit.Value.Item, hit.Value.Index);
        }

        private void FinishWire(SchemeSymbolVisual? endItem, int endIndex)
        {
            var waypoints = new List<Point>();
            if (endItem != null)
                waypoints.AddRange(_wirePoints.Skip(1).SkipLast(1));
            else
                waypoints.AddRange(_wirePoints.Skip(1));

            var wire = new SchemeWireVisual
            {
                StartItem = _wireStartItem,
                StartIndex = _wireStartIndex,
                EndItem = endItem,
                EndIndex = endIndex,
                Waypoints = waypoints,
            };
            // Подписка на клик — один раз на весь жизненный цикл объекта
            // wire (сам объект переиспользуется между Undo и Redo, только
            // добавляется/убирается из Children и списка _wires), поэтому
            // подписка размещена здесь, а не внутри Do() — иначе при каждом
            // Redo добавлялся бы ещё один дублирующий обработчик события.
            wire.MouseLeftButtonDown += (s, e) => { Select(wire); e.Handled = true; };

            void Do()
            {
                Children.Add(wire);
                _wires.Add(wire);
                _wireStartItem?.ConnectedWires.Add(wire);
                endItem?.ConnectedWires.Add(wire);
                wire.RefreshGeometry();
                wire.Visibility = Layers.IsVisible(wire.Layer) ? Visibility.Visible : Visibility.Collapsed;
                SceneChanged?.Invoke();
            }
            void UndoAdd()
            {
                Children.Remove(wire);
                _wires.Remove(wire);
                _wireStartItem?.ConnectedWires.Remove(wire);
                endItem?.ConnectedWires.Remove(wire);
                SceneChanged?.Invoke();
            }

            Undo.Push(new DelegateCommand(Do, UndoAdd, "Добавление провода"));
            _wirePoints.Clear();
            _wireStartItem = null;
            SetMode(CanvasMode.Select);
            StatusChanged?.Invoke("Провод создан");
        }

        private (SchemeSymbolVisual Item, int Index, Point Point)? NearestTerminal(Point canvasPos)
        {
            (SchemeSymbolVisual, int, Point)? best = null;
            double bestDist = SnapRadius;
            foreach (var s in _symbols)
            {
                var terms = s.TerminalsOnCanvas();
                for (int i = 0; i < terms.Length; i++)
                {
                    var d = (terms[i] - canvasPos).Length;
                    if (d < bestDist) { bestDist = d; best = (s, i, terms[i]); }
                }
            }
            return best;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            var pos = e.GetPosition(this);

            if (Mode == CanvasMode.Wire)
            {
                // Canvas — не Control, поэтому у него нет отдельного события
                // двойного клика; WPF сообщает о нём через ClickCount == 2
                // прямо в обычном MouseLeftButtonDown.
                if (e.ClickCount >= 2 && _wirePoints.Count > 1)
                {
                    FinishWire(null, 0);
                    e.Handled = true;
                    return;
                }
                HandleWireClick(pos);
                // Помечаем обработанным, чтобы клик в режиме трассировки не
                // также попадал в обработчик "разместить символ из палитры"
                // в MainWindow (оба подписаны на один и тот же маршрутизируемый
                // экземпляр события на этом элементе).
                e.Handled = true;
                return;
            }
            // клик по пустому месту — проверим провода на попадание, иначе снимем выделение
            var wire = _wires.FirstOrDefault(w => w.HitTestCanvasPoint(pos));
            Select(wire);
            if (wire != null)
            {
                // попали по проводу — не даём обработчику размещения из
                // палитры (MainWindow) сработать поверх него
                e.Handled = true;
            }
            // если wire == null — это настоящий клик по пустому месту;
            // событие остаётся необработанным, чтобы MainWindow мог
            // разместить выбранный в палитре символ именно здесь
        }

        public void Select(object? item)
        {
            if (Selected is SchemeSymbolVisual prevSym) { prevSym.IsSelected = false; prevSym.InvalidateVisual(); }
            if (Selected is SchemeWireVisual prevWire) { prevWire.IsSelected = false; prevWire.InvalidateVisual(); }
            Selected = item;
            if (item is SchemeSymbolVisual sym) { sym.IsSelected = true; sym.InvalidateVisual(); }
            if (item is SchemeWireVisual wire) { wire.IsSelected = true; wire.InvalidateVisual(); }
            SelectionChanged?.Invoke(item);
        }

        public void DeleteSelected()
        {
            if (Selected is SchemeSymbolVisual sym)
            {
                var connected = sym.ConnectedWires.ToList();
                var pos = new Point(GetLeft(sym), GetTop(sym));
                void Do()
                {
                    Children.Remove(sym);
                    _symbols.Remove(sym);
                    foreach (var w in connected) { Children.Remove(w); _wires.Remove(w); }
                    SceneChanged?.Invoke();
                }
                void UndoDel()
                {
                    SetLeft(sym, pos.X); SetTop(sym, pos.Y);
                    Children.Add(sym);
                    _symbols.Add(sym);
                    foreach (var w in connected) { Children.Add(w); _wires.Add(w); w.RefreshGeometry(); }
                    SceneChanged?.Invoke();
                }
                Undo.Push(new DelegateCommand(Do, UndoDel, "Удаление"));
                Select(null);
            }
            else if (Selected is SchemeWireVisual wire)
            {
                void Do() { Children.Remove(wire); _wires.Remove(wire); SceneChanged?.Invoke(); }
                void UndoDel() { Children.Add(wire); _wires.Add(wire); wire.RefreshGeometry(); SceneChanged?.Invoke(); }
                Undo.Push(new DelegateCommand(Do, UndoDel, "Удаление провода"));
                Select(null);
            }
        }

        public void RotateSelected()
        {
            if (Selected is SchemeSymbolVisual sym)
            {
                sym.RotationAngle = (sym.RotationAngle + 90) % 360;
                SceneChanged?.Invoke();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == Key.Escape && Mode == CanvasMode.Wire)
            {
                _wirePoints.Clear();
                _wireStartItem = null;
                SetMode(CanvasMode.Select);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Delete || e.Key == Key.Back)
            {
                DeleteSelected();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.R && Selected is SchemeSymbolVisual)
            {
                RotateSelected();
                e.Handled = true;
            }
        }

        /// <summary>Добавляет уже сконструированный провод напрямую, в
        /// обход undo-стека и режима трассировки — используется при
        /// загрузке проекта из файла (ProjectService.Load).</summary>
        public void AddWireDirect(SchemeWireVisual wire, SchemeSymbolVisual? start, SchemeSymbolVisual? end)
        {
            Children.Add(wire);
            _wires.Add(wire);
            start?.ConnectedWires.Add(wire);
            end?.ConnectedWires.Add(wire);
            wire.MouseLeftButtonDown += (s, e) => { Select(wire); e.Handled = true; };
            wire.RefreshGeometry();
            wire.Visibility = Layers.IsVisible(wire.Layer) ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Очищает холст. resetLayers=true (по умолчанию) также
        /// сбрасывает слои к стандартному набору — используется при
        /// "Новый проект"; при загрузке файла ProjectService сам вызывает
        /// это с resetLayers=false и затем восстанавливает слои из файла.</summary>
        public void ClearAll(bool resetLayers = true)
        {
            Children.Clear();
            _symbols.Clear();
            _wires.Clear();
            Undo.Clear();
            Select(null);
            if (resetLayers)
                Layers.FromList(new List<(string, bool)>());
        }
    }

    public sealed class DelegateCommand : IUndoableCommand
    {
        private readonly Action _do;
        private readonly Action _undo;
        public string Description { get; }
        public DelegateCommand(Action doAction, Action undoAction, string description)
        {
            _do = doAction; _undo = undoAction; Description = description;
        }
        public void Do() => _do();
        public void Undo() => _undo();
    }
}
