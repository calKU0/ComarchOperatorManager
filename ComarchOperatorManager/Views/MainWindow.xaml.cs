using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ComarchOperatorManager.ViewModels;

namespace ComarchOperatorManager.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _model;

    public MainWindow(MainViewModel model)
    {
        InitializeComponent();

        _model = model;
        DataContext = model;

        Loaded += async (_, _) => await _model.RefreshAsync();
    }

    /// <summary>Double-clicking a row (rather than empty space) opens the printout.</summary>
    private void Table_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindRow(source) is not null &&
            _model.PrintCommand.CanExecute(null))
        {
            _model.PrintCommand.Execute(null);
        }
    }

    private static DataGridRow? FindRow(DependencyObject? element)
    {
        while (element is not null and not DataGridRow)
        {
            element = element is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);
        }

        return element as DataGridRow;
    }
}
