using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using VibeCode.MdEditor.Core.Models;
using Windows.UI.Text;

namespace VibeCode.MdEditor.Models;

public sealed class OutlineItemViewModel
{
    public OutlineItemViewModel(OutlineItem item)
    {
        Level = item.Level;
        Title = item.Title;
        LineNumber = item.LineNumber;
    }

    public int Level { get; }

    public string Title { get; }

    public int LineNumber { get; }

    public Thickness IndentPadding => new(Math.Max(0, Level - 1) * 12, 4, 8, 4);

    public FontWeight TitleFontWeight => Level <= 2 ? FontWeights.SemiBold : FontWeights.Normal;

    public double TitleFontSize => Level switch
    {
        1 => 13.5,
        2 => 13,
        _ => 12.5,
    };

    public string ToolTipText => $"H{Level}（第 {LineNumber} 行）：{Title}";
}
