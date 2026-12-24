using System.Windows.Controls;

namespace MachineWidget.App;

public partial class HistoryTab : UserControl
{
    public HistoryTab()
    {
        InitializeComponent();
        Chart.Picked += (moment, metric) =>
        {
            var widget = (WidgetViewModel)DataContext;
            widget.SelectMetric.Execute(metric);
            widget.Moment = moment;
        };
    }
}
