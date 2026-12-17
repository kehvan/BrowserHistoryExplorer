using System.ComponentModel;

namespace BrowserHistoryExplorer.Models;

/// <summary>Header of a grid column: its caption plus the filter text typed beneath it.</summary>
public sealed class ColumnFilter : INotifyPropertyChanged
{
    private string _text = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title { get; set; } = "";

    public HistoryColumn Column { get; set; }

    public string Text
    {
        get => _text;
        set
        {
            value ??= "";
            if (_text == value)
            {
                return;
            }

            _text = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
        }
    }

    public bool Matches(HistoryEntry entry) =>
        Text.Length == 0 || entry.GetText(Column).Contains(Text, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Title;
}
