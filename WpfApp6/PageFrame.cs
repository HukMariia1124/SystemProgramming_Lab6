 using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WpfApp6;

// Один кадр фізичної пам'яті
public sealed class PageFrame : INotifyPropertyChanged
{
    private int? _processId;
    private int? _pageNumber;
    private int _lastUsedAt;
    private string _state = "Вільний";

    // Створює кадр з номером у таблиці
    public PageFrame(int index)
    {
        Index = index;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Index { get; }

    public int DisplayIndex => Index + 1;

    public bool IsFree => _pageNumber is null;

    public int LastUsedAt => _lastUsedAt;

    public string ProcessLabel => _processId is null ? "-" : $"P{_processId}";

    public string PageLabel => _pageNumber is null ? "-" : _pageNumber.Value.ToString();

    public string FullPageLabel => _processId is null || _pageNumber is null ? "порожній кадр" : $"P{_processId}:{_pageNumber}";

    public string LastUsedLabel => IsFree ? "-" : _lastUsedAt.ToString();

    public string State
    {
        get => _state;
        set
        {
            if (_state == value)
            {
                return;
            }

            _state = value;
            OnPropertyChanged();
        }
    }

    // Перевіряє, чи лежить у кадрі потрібна сторінка
    public bool Contains(int processId, int pageNumber)
    {
        return _processId == processId && _pageNumber == pageNumber;
    }

    // Завантажує нову сторінку в кадр
    public void Load(ReferenceEntry reference, int step)
    {
        _processId = reference.ProcessId;
        _pageNumber = reference.PageNumber;
        _lastUsedAt = step;
        _state = "Завантажено";
        NotifyAll();
    }

    // Оновлює час останнього звернення при HIT
    public void Touch(int step)
    {
        _lastUsedAt = step;
        _state = "Повторне звернення";
        NotifyAll();
    }

    // Оновлює всі властивості, які показуються в інтерфейсі
    private void NotifyAll()
    {
        OnPropertyChanged(nameof(ProcessLabel));
        OnPropertyChanged(nameof(PageLabel));
        OnPropertyChanged(nameof(FullPageLabel));
        OnPropertyChanged(nameof(LastUsedAt));
        OnPropertyChanged(nameof(LastUsedLabel));
        OnPropertyChanged(nameof(State));
    }

    // Повідомляє WPF, що властивість змінилася
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
