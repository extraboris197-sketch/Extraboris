using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Electric2D.Controls;
using Electric2D.Models;
using Electric2D.Services;
using Microsoft.Win32;

namespace Electric2D
{
    public partial class MainWindow : Window
    {
        private string? _currentFile;
        private readonly Dictionary<string, string> _meta = new() { ["title"] = "Электрическая схема" };
        private readonly string _autosavePath;
        private readonly DispatcherTimer _autosaveTimer;

        // при выборе элемента в палитре и последующем клике по пустому
        // месту холста — там создаётся соответствующий символ
        private SymbolSpec? _selectedPaletteSpec;

        public MainWindow()
        {
            InitializeComponent();

            PaletteList.ItemsSource = SymbolCatalog.All;
            PaletteList.SelectionChanged += (s, e) =>
                _selectedPaletteSpec = PaletteList.SelectedItem as SymbolSpec;

            WireKindCombo.ItemsSource = Enum.GetValues(typeof(WireKind));

            LayersList.ItemsSource = Canvas.Layers.Layers;
            SymbolLayerCombo.ItemsSource = Canvas.Layers.Layers;
            WireLayerCombo.ItemsSource = Canvas.Layers.Layers;

            Canvas.SelectionChanged += OnCanvasSelectionChanged;
            Canvas.StatusChanged += msg => StatusText.Text = msg;

            _autosavePath = Path.Combine(Path.GetTempPath(), "electric2d_wpf_autosave.e2dw.json");
            _autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _autosaveTimer.Tick += (s, e) => DoAutosave();
            _autosaveTimer.Start();

            Loaded += (s, e) => OfferAutosaveRecovery();

            CommandBindings.Add(new System.Windows.Input.CommandBinding(ApplicationCommands.New, (s, e) => NewProject()));
            CommandBindings.Add(new System.Windows.Input.CommandBinding(ApplicationCommands.Open, (s, e) => OpenProject()));
            CommandBindings.Add(new System.Windows.Input.CommandBinding(ApplicationCommands.Save, (s, e) => SaveProject()));
            InputBindings.Add(new KeyBinding(ApplicationCommands.New, new KeyGesture(Key.N, ModifierKeys.Control)));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Open, new KeyGesture(Key.O, ModifierKeys.Control)));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Save, new KeyGesture(Key.S, ModifierKeys.Control)));
        }

        // --- палитра → размещение на холсте -------------------------------
        private void Canvas_ClickForPlacement(object sender, MouseButtonEventArgs e)
        {
            if (Canvas.Mode != CanvasMode.Select) return;
            if (_selectedPaletteSpec == null) return;
            var pos = e.GetPosition(Canvas);
            Canvas.AddSymbol(_selectedPaletteSpec.Key, pos);
        }

        // --- панель свойств -------------------------------------------------
        private bool _suppressPropsEvents;

        private void OnCanvasSelectionChanged(object? selected)
        {
            _suppressPropsEvents = true;
            if (selected is SchemeSymbolVisual sym)
            {
                PropTitle.Text = sym.Spec.Title;
                SymbolPropsPanel.Visibility = Visibility.Visible;
                WirePropsPanel.Visibility = Visibility.Collapsed;
                DesignationBox.Text = sym.Designation;
                LabelBox.Text = sym.Label;
                ArticleBox.Text = sym.Article;
                SymbolLayerCombo.SelectedItem = Canvas.Layers.Layers.FirstOrDefault(l => l.Name == sym.Layer);
            }
            else if (selected is SchemeWireVisual wire)
            {
                PropTitle.Text = "Проводник";
                SymbolPropsPanel.Visibility = Visibility.Collapsed;
                WirePropsPanel.Visibility = Visibility.Visible;
                WireKindCombo.SelectedItem = wire.Kind;
                WireLabelBox.Text = wire.WireLabel;
                WireLayerCombo.SelectedItem = Canvas.Layers.Layers.FirstOrDefault(l => l.Name == wire.Layer);
            }
            else
            {
                PropTitle.Text = "Нет выделенного элемента";
                SymbolPropsPanel.Visibility = Visibility.Collapsed;
                WirePropsPanel.Visibility = Visibility.Collapsed;
            }
            _suppressPropsEvents = false;
        }

        private void SymbolProps_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressPropsEvents) return;
            if (Canvas.Selected is not SchemeSymbolVisual sym) return;
            sym.Designation = DesignationBox.Text;
            sym.Label = LabelBox.Text;
            sym.Article = ArticleBox.Text;
            sym.InvalidateVisual();
        }

        private void WireProps_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressPropsEvents) return;
            if (Canvas.Selected is not SchemeWireVisual wire) return;
            if (WireKindCombo.SelectedItem is WireKind kind) wire.Kind = kind;
            wire.WireLabel = WireLabelBox.Text;
            wire.InvalidateVisual();
        }

        private void SymbolLayerCombo_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressPropsEvents) return;
            if (Canvas.Selected is not SchemeSymbolVisual sym) return;
            if (SymbolLayerCombo.SelectedItem is LayerInfo layer)
            {
                sym.Layer = layer.Name;
                Canvas.ApplyLayerVisibility();
            }
        }

        private void WireLayerCombo_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressPropsEvents) return;
            if (Canvas.Selected is not SchemeWireVisual wire) return;
            if (WireLayerCombo.SelectedItem is LayerInfo layer)
            {
                wire.Layer = layer.Name;
                Canvas.ApplyLayerVisibility();
            }
        }

        // --- панель слоёв ---------------------------------------------------
        private void AddLayer_Click(object sender, RoutedEventArgs e)
        {
            var name = NewLayerBox.Text.Trim();
            if (string.IsNullOrEmpty(name)) return;
            if (Canvas.Layers.AddLayer(name))
                NewLayerBox.Clear();
            else
                MessageBox.Show(this, "Слой с таким именем уже существует, либо имя пустое.",
                    "Слои", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void RemoveLayer_Click(object sender, RoutedEventArgs e)
        {
            if (LayersList.SelectedItem is not LayerInfo layer)
            {
                MessageBox.Show(this, "Сначала выберите слой в списке.", "Слои",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (layer.Name == LayerManager.DefaultLayer)
            {
                MessageBox.Show(this, "Слой \"Основной\" нельзя удалить — это слой по умолчанию.",
                    "Слои", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Canvas.Layers.RemoveLayer(layer.Name);
        }

        // --- тулбар -----------------------------------------------------------
        private void SelectMode_Click(object sender, RoutedEventArgs e)
        {
            SelectModeButton.IsChecked = true;
            WireModeButton.IsChecked = false;
            Canvas.SetMode(CanvasMode.Select);
        }

        private void WireMode_Click(object sender, RoutedEventArgs e)
        {
            WireModeButton.IsChecked = true;
            SelectModeButton.IsChecked = false;
            Canvas.SetMode(CanvasMode.Wire);
        }

        private void Delete_Click(object sender, RoutedEventArgs e) => Canvas.DeleteSelected();
        private void Rotate_Click(object sender, RoutedEventArgs e) => Canvas.RotateSelected();
        private void Undo_Click(object sender, RoutedEventArgs e) => Canvas.Undo.Undo();
        private void Redo_Click(object sender, RoutedEventArgs e) => Canvas.Undo.Redo();

        // --- файл ------------------------------------------------------------
        private void NewProject_Click(object sender, RoutedEventArgs e) => NewProject();
        private void OpenProject_Click(object sender, RoutedEventArgs e) => OpenProject();
        private void SaveProject_Click(object sender, RoutedEventArgs e) => SaveProject();
        private void SaveProjectAs_Click(object sender, RoutedEventArgs e) => SaveProjectAs();
        private void Quit_Click(object sender, RoutedEventArgs e) => Close();

        private void NewProject()
        {
            Canvas.ClearAll();
            _currentFile = null;
            Title = "Electric2D — редактор электрических схем";
        }

        private void OpenProject()
        {
            var dlg = new OpenFileDialog { Filter = "Electric2D проект (*.e2dw.json)|*.e2dw.json|Все файлы (*.*)|*.*" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                var meta = ProjectService.Load(Canvas, dlg.FileName);
                _meta.Clear();
                foreach (var kv in meta) _meta[kv.Key] = kv.Value;
                _currentFile = dlg.FileName;
                Title = $"Electric2D — {dlg.FileName}";
                StatusText.Text = $"Открыто: {dlg.FileName}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка открытия", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SaveProject()
        {
            if (_currentFile == null) { SaveProjectAs(); return; }
            ProjectService.Save(Canvas, _currentFile, _meta);
            StatusText.Text = $"Сохранено: {_currentFile}";
        }

        private void SaveProjectAs()
        {
            var dlg = new SaveFileDialog { Filter = "Electric2D проект (*.e2dw.json)|*.e2dw.json", FileName = "схема.e2dw.json" };
            if (dlg.ShowDialog() != true) return;
            ProjectService.Save(Canvas, dlg.FileName, _meta);
            _currentFile = dlg.FileName;
            Title = $"Electric2D — {dlg.FileName}";
            StatusText.Text = $"Сохранено: {dlg.FileName}";
        }

        // --- автосохранение ----------------------------------------------------
        private void OfferAutosaveRecovery()
        {
            if (!File.Exists(_autosavePath)) return;
            var result = MessageBox.Show(this,
                "Найдена автосохранённая версия схемы (после сбоя или закрытия без сохранения). Загрузить её?",
                "Восстановление", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    var meta = ProjectService.Load(Canvas, _autosavePath);
                    _meta.Clear();
                    foreach (var kv in meta) _meta[kv.Key] = kv.Value;
                    StatusText.Text = "Восстановлено из автосохранения";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Ошибка восстановления", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void DoAutosave()
        {
            try { ProjectService.Save(Canvas, _autosavePath, _meta); }
            catch { /* автосохранение не должно мешать работе при ошибке */ }
        }

        // --- экспорт --------------------------------------------------------------
        private void ExportPng_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "PNG (*.png)|*.png", FileName = "схема.png" };
            if (dlg.ShowDialog() != true) return;
            ExportService.ExportPng(Canvas, dlg.FileName);
            StatusText.Text = $"Экспортировано: {dlg.FileName}";
        }

        private void ExportXps_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "XPS (*.xps)|*.xps", FileName = "схема.xps" };
            if (dlg.ShowDialog() != true) return;
            ExportService.ExportXps(Canvas, dlg.FileName);
            StatusText.Text = $"Экспортировано: {dlg.FileName}. Чтобы получить PDF — откройте .xps и выберите печать на принтер \"Microsoft Print to PDF\".";
        }

        private void Print_Click(object sender, RoutedEventArgs e) => ExportService.Print(Canvas, this);
    }
}
