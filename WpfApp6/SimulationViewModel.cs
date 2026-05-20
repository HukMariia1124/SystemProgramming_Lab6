using System.Collections.ObjectModel;

namespace WpfApp6;

// Модель даних для прив'язки кадрів до інтерфейсу
public sealed class SimulationViewModel
{
    public ObservableCollection<PageFrame> Frames { get; } = [];
}
