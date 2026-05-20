namespace WpfApp6;

// Знімок стану кадрів після одного кроку
public sealed record HistorySnapshot(IReadOnlyList<string> FrameValues, bool IsFault);
