using System.Windows.Controls;

namespace RetroCleaner.App.Views;

public partial class ComingSoonView : UserControl
{
    public ComingSoonView()
    {
        InitializeComponent();
    }

    public ComingSoonView(string number, string name, string summary, IEnumerable<string> planned)
        : this()
    {
        ChannelLabel.Text = $"CANAL {number}";
        TitleLabel.Text = name;
        SummaryLabel.Text = summary;
        PlannedList.ItemsSource = planned;
    }
}
