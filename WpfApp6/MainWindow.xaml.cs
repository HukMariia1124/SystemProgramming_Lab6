using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WpfApp6;

public partial class MainWindow : Window
{
    private readonly SimulationViewModel _viewModel = new();
    private readonly DispatcherTimer _timer = new();
    private readonly List<ReferenceEntry> _references = [];
    private readonly List<HistorySnapshot> _history = [];

    private int _stepIndex;
    private int _faults;
    private int _hits;
    private bool _isRunning;

    public MainWindow()
    {
        InitializeComponent();

        DataContext = _viewModel;
        _timer.Tick += (_, _) => ExecuteNextStep();

        GenerateReferenceString();
        ResetSimulation();
    }

    // Генерує новий рядок звернень і починає симуляцію спочатку
    private void BtnGenerate_Click(object sender, RoutedEventArgs e)
    {
        GenerateReferenceString();
        ResetSimulation();
    }

    // Виконує один крок алгоритму вручну
    private void BtnStep_Click(object sender, RoutedEventArgs e)
    {
        StopTimer();
        ExecuteNextStep();
    }

    // Запускає або призупиняє автоматичне виконання
    private void BtnStart_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning)
        {
            StopTimer();
            SetStatus("⏸  Пауза", "Симуляцію призупинено. Можна виконувати кроки вручну.", "#3A3420", "#FAB387");
            return;
        }

        if (!EnsureReadyForRun())
        {
            return;
        }

        _timer.Interval = TimeSpan.FromMilliseconds(ReadInt(TxtInterval, 650, 100, 5000));
        _timer.Start();
        _isRunning = true;
        BtnStart.Content = "⏸ Пауза";
        SetStatus("▶  Виконується", "LRU обробляє рядок звернень до сторінок.", "#1E3A1E", "#A6E3A1");
    }

    // Скидає таблицю, лог і лічильники
    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        ResetSimulation();
    }

    // Забороняє вводити нечислові символи в числові поля
    private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);  
    }

    // Формує послідовність звернень з локальністю
    private void GenerateReferenceString()
    {
        var frameCount = ReadInt(TxtFrameCount, 5, 5, 100);
        var pageCount = ReadInt(TxtPageCount, 10, 10, 999);
        var processCount = ReadInt(TxtProcessCount, 5, 5, 100);
        var referenceCount = ReadInt(TxtReferenceCount, 36, 1, 500);
        var seed = ReadInt(TxtSeed, 6, 0, int.MaxValue);
        var random = new Random(seed);
        var result = new List<string>();
        var hotProcessCount = Math.Min(2, processCount);
        var hotPageCount = Math.Min(3, pageCount);

        for (var i = 0; i < referenceCount; i++)
        {
            // Більшість звернень іде до малої активної області
            var useLocality = random.NextDouble() < 0.85;
            var processId = useLocality
                ? random.Next(1, hotProcessCount + 1)
                : random.Next(1, processCount + 1);
            var page = useLocality
                ? random.Next(0, hotPageCount)
                : random.Next(0, pageCount);
            result.Add($"P{processId}:{page}");
        }

        TxtReferenceString.Text = string.Join(" ", result);
        TxtStatusDetail.Text = $"Згенеровано {referenceCount} звернень з локальністю 85%: активна область P1-P{hotProcessCount}, сторінки 0-{hotPageCount - 1}.";
    }

    // Очищає поточну симуляцію і створює порожні кадри пам'яті
    private void ResetSimulation()
    {
        StopTimer();
        _stepIndex = 0;
        _faults = 0;
        _hits = 0;
        _viewModel.Frames.Clear();
        _history.Clear();

        _references.Clear();
        _references.AddRange(ParseReferenceString());

        var frameCount = ReadInt(TxtFrameCount, 5, 5, 100);
        for (var i = 0; i < frameCount; i++)
        {
            _viewModel.Frames.Add(new PageFrame(i));
        }
        RenderLruHistoryTable();

        LogBox.Document.Blocks.Clear();

        UpdateStatistics();
        SetStatus("⬤  Готово до запуску", "Натисніть ▶ Запустити або ⏭ Крок.", "#1E3A1E", "#A6E3A1");
    }

    // Перевіряє, чи є що виконувати
    private bool EnsureReadyForRun()
    {
        if (_references.Count == 0)
        {
            ResetSimulation();
        }

        if (_stepIndex >= _references.Count)
        {
            SetStatus("✔  Завершено", "Усі звернення вже оброблено. Скиньте симуляцію для нового запуску.", "#1E3A1E", "#A6E3A1");
            return false;
        }

        return true;
    }

    // Виконує одне звернення до сторінки за алгоритмом LRU
    private void ExecuteNextStep()
    {
        if (!EnsureReadyForRun())
        {
            StopTimer();
            return;
        }

        var reference = _references[_stepIndex];
        var requestLabel = reference.ToString();
        var stepNumber = _stepIndex + 1;
        var hitFrame = _viewModel.Frames.FirstOrDefault(frame => frame.Contains(reference.ProcessId, reference.PageNumber));

        var isReplacementFault = false;
        if (hitFrame is not null)
        {
            // HIT: сторінка вже в пам'яті, тому оновлюємо час звернення
            _hits++;
            hitFrame.Touch(stepNumber);
            AppendLog($"{stepNumber,2}. {requestLabel,-7} HIT  -> сторінка вже у кадрі {hitFrame.DisplayIndex}; останнє звернення = {stepNumber}.", "#A6E3A1");
        }
        else
        {
            var freeFrame = _viewModel.Frames.FirstOrDefault(frame => frame.IsFree);
            if (freeFrame is not null)
            {
                // LOAD: є вільний кадр, заміщення ще не потрібне
                freeFrame.Load(reference, stepNumber);
                AppendLog($"{stepNumber,2}. {requestLabel,-7} LOAD  -> вільний кадр {freeFrame.DisplayIndex}, сторінку завантажено.", "#FAB387");
            }
            else
            {
                // FAULT: усі кадри зайняті, треба витіснити LRU-сторінку
                isReplacementFault = true;
                _faults++;
                var victim = SelectLruVictim();
                var oldPage = victim.FullPageLabel;
                var oldLastUsed = victim.LastUsedAt;

                victim.Load(reference, stepNumber);
                AppendLog($"{stepNumber,2}. {requestLabel,-7} FAULT -> LRU вибрав кадр {victim.DisplayIndex}: {oldPage} витіснено, бо останнє звернення було на кроці {oldLastUsed}.", "#F38BA8");
            }
        }

        _history.Add(CaptureHistory(isReplacementFault));
        RenderLruHistoryTable();
        _stepIndex++;
        UpdateStatistics();

        if (_stepIndex >= _references.Count)
        {
            StopTimer();
            SetStatus("✔  Симуляцію завершено", $"Оброблено {_references.Count} звернень. Page faults: {_faults}, hits: {_hits}.", "#1E3A1E", "#A6E3A1");
            AppendLog($"Підсумок: page faults={_faults}, hits={_hits}, коефіцієнт fault={CalculateFaultRate():0.0}%.", "#89B4FA");
        }
    }

    // Обирає кадр, до якого найдовше не було звернення
    private PageFrame SelectLruVictim()
    {
        return _viewModel.Frames.MinBy(frame => frame.LastUsedAt) ?? _viewModel.Frames[0];
    }

    // Запам'ятовує стан кадрів після поточного кроку
    private HistorySnapshot CaptureHistory(bool isFault)
    {
        var frameValues = _viewModel.Frames
            .Select(frame => frame.IsFree ? string.Empty : frame.FullPageLabel)
            .ToList();

        return new HistorySnapshot(frameValues, isFault);
    }

    // Перемальовує таблицю
    private void RenderLruHistoryTable()
    {
        LruHistoryGrid.Children.Clear();
        LruHistoryGrid.RowDefinitions.Clear();
        LruHistoryGrid.ColumnDefinitions.Clear();

        var frameCount = _viewModel.Frames.Count;
        var rowCount = frameCount + 2;
        var columnCount = _references.Count + 1;

        LruHistoryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        for (var i = 1; i < columnCount; i++)
        {
            LruHistoryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
        }

        for (var i = 0; i < rowCount; i++)
        {
            LruHistoryGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
        }

        AddTableCell("Звернення до сторінок", 0, 0, bold: true, alignLeft: true);
        for (var i = 0; i < _references.Count; i++)
        {
            // Верхній рядок містить усю послідовність звернень
            AddTableCell(_references[i].ToString(), 0, i + 1, bold: true);
        }

        AddTableCell("Алгоритм LRU", 1, 0, alignLeft: true);
        for (var row = 2; row <= frameCount; row++)
        {
            AddTableCell(string.Empty, row, 0);
        }

        AddTableCell($"{_faults} page faults", frameCount + 1, 0, bold: true, italic: true, alignLeft: true);

        for (var column = 0; column < _references.Count; column++)
        {
            if (column >= _history.Count)
            {
                // Майбутні кроки залишаються порожніми
                for (var row = 0; row < frameCount; row++)
                {
                    AddTableCell(string.Empty, row + 1, column + 1);
                }

                AddTableCell(string.Empty, frameCount + 1, column + 1);
                continue;
            }

            var snapshot = _history[column];
            for (var row = 0; row < frameCount; row++)
            {
                AddTableCell(snapshot.FrameValues[row], row + 1, column + 1);
            }

            AddTableCell(snapshot.IsFault ? "F" : string.Empty, frameCount + 1, column + 1, bold: snapshot.IsFault);
        }
    }

    // Додає одну клітинку до таблиці LRU
    private void AddTableCell(string text, int row, int column, bool bold = false, bool italic = false, bool alignLeft = false)
    {
        var border = new Border
        {
            BorderBrush = BrushFromHex("#6C7086"),
            BorderThickness = new Thickness(0.7),
            Background = row == 0 ? BrushFromHex("#313244") : BrushFromHex("#1E1E2E")
        };

        var textBlock = new TextBlock
        {
            Text = text,
            Foreground = row == 0 ? BrushFromHex("#CDD6F4") : BrushFromHex("#E5E9F0"),
            FontSize = 13,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            FontStyle = italic ? FontStyles.Italic : FontStyles.Normal,
            TextAlignment = alignLeft ? TextAlignment.Left : TextAlignment.Center,
            HorizontalAlignment = alignLeft ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 8, 0)
        };

        border.Child = textBlock;
        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        LruHistoryGrid.Children.Add(border);
    }

    // Розбирає введений рядок звернень у список об'єктів
    private List<ReferenceEntry> ParseReferenceString()
    {
        var text = TxtReferenceString.Text.Trim();
        var pageCount = ReadInt(TxtPageCount, 10, 10, 999);
        var processCount = ReadInt(TxtProcessCount, 5, 5, 100);
        var result = new List<ReferenceEntry>();

        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        var tokens = Regex.Split(text, @"[\s,;]+")
            .Where(token => !string.IsNullOrWhiteSpace(token));

        foreach (var token in tokens)
        {
            var match = Regex.Match(token.Trim(), @"^(?:P(?<process>\d+):)?(?<page>\d+)$");
            if (!match.Success)
            {
                continue;
            }

            var processId = match.Groups["process"].Success
                ? Clamp(int.Parse(match.Groups["process"].Value), 1, processCount)
                : 1;
            var page = Clamp(int.Parse(match.Groups["page"].Value), 0, pageCount - 1);
            result.Add(new ReferenceEntry(processId, page));
        }

        return result;
    }

    // Оновлює статистику на лівій панелі
    private void UpdateStatistics()
    {
        TxtSteps.Text = $"{_stepIndex} / {_references.Count}";
        TxtFaults.Text = _faults.ToString();
        TxtHits.Text = _hits.ToString();
        TxtFaultRate.Text = $"{CalculateFaultRate():0.0}%";
        Progress.Maximum = Math.Max(1, _references.Count);
        Progress.Value = _stepIndex;
    }

    // Рахує відсоток заміщень від кількості виконаних звернень
    private double CalculateFaultRate()
    {
        return _stepIndex == 0 ? 0 : _faults * 100.0 / _stepIndex;
    }

    // Зупиняє автоматичний режим
    private void StopTimer()
    {
        _timer.Stop();
        _isRunning = false;
        BtnStart.Content = "▶ Запустити";
    }

    // Змінює текст і колір статусу
    private void SetStatus(string status, string detail, string background, string foreground)
    {
        StatusPanel.Background = BrushFromHex(background);
        TxtStatus.Text = status;
        TxtStatus.Foreground = BrushFromHex(foreground);
        TxtStatusDetail.Text = detail;
    }

    // Додає рядок у лог виконання
    private void AppendLog(string message, string color)
    {
        var paragraph = new Paragraph(new Run(message))
        {
            Margin = new Thickness(0, 0, 0, 4),
            Foreground = BrushFromHex(color)
        };

        LogBox.Document.Blocks.Add(paragraph);

        if (ChkAutoScroll.IsChecked == true)
        {
            LogScroller.ScrollToEnd();
        }
    }

    // Зчитує число з TextBox і обмежує його заданими межами
    private static int ReadInt(TextBox textBox, int fallback, int min, int max)
    {
        return int.TryParse(textBox.Text, out var value) ? Clamp(value, min, max) : fallback;
    }

    // Повертає число в межах min і max
    private static int Clamp(int value, int min, int max)
    {
        return Math.Min(Math.Max(value, min), max);
    }

    // Створює пензель з HEX-кольору
    private static SolidColorBrush BrushFromHex(string hex)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    }
}
