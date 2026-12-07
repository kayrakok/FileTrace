using System.Windows.Controls;
using System.Windows.Input;
using FileTrace.App.ViewModels;

namespace FileTrace.App.Views;

public partial class TimelineView : UserControl
{
    public TimelineView() => InitializeComponent();

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem { DataContext: EventItem item } && DataContext is TimelineViewModel vm)
            vm.OpenFileCommand.Execute(item);
    }
}
