using System.Windows.Controls;
using System.Windows.Input;
using FileTrace.App.ViewModels;

namespace FileTrace.App.Views;

public partial class FoldersView : UserControl
{
    public FoldersView() => InitializeComponent();

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem { DataContext: EventItem item } && DataContext is FoldersViewModel vm)
            vm.OpenFileCommand.Execute(item);
    }
}
