using System.Windows;
using System.Windows.Controls;
using ChatSystem.Server.ViewModels;

namespace ChatSystem.Server.Views;

public partial class LogsView : UserControl
{
    private LogsVM? _vm;

    public LogsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => ScrollToEnd();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm != null) _vm.RowAdded -= OnRowAdded;
        _vm = e.NewValue as LogsVM;
        if (_vm != null) _vm.RowAdded += OnRowAdded;
    }

    private void OnRowAdded()
    {
        if (_vm != null && _vm.AutoScroll) ScrollToEnd();
    }

    private void ScrollToEnd()
    {
        int count = LogList.Items.Count;
        if (count > 0) LogList.ScrollIntoView(LogList.Items[count - 1]);
    }
}
