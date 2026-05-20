namespace WpfApp6;

// Одне звернення процесу до сторінки
public sealed record ReferenceEntry(int ProcessId, int PageNumber)
{
    public string PageLabel => $"P{ProcessId}:{PageNumber}";

    // Повертає звернення у вигляді P1:2
    public override string ToString()
    {
        return PageLabel;
    }
}
