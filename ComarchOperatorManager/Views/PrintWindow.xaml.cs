using System.Windows;
using ComarchOperatorManager.ViewModels;

namespace ComarchOperatorManager.Views;

public partial class PrintWindow : Window
{
    public PrintWindow(PrintViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
