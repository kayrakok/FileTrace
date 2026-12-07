using System.Windows.Controls;
using System.Windows.Input;

namespace FileTrace.App.Views;

public partial class FindView : UserControl
{
    public FindView()
    {
        InitializeComponent();
        Loaded += (_, _) => Keyboard.Focus(Query);
    }
}
