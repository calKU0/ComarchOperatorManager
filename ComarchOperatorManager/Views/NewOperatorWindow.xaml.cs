using System.Windows;
using ComarchOperatorManager.ViewModels;

namespace ComarchOperatorManager.Views;

public partial class NewOperatorWindow : Window
{
    public NewOperatorWindow(NewOperatorViewModel model)
    {
        InitializeComponent();
        DataContext = model;

        model.Saved += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        Loaded += (_, _) => AcronymField.Focus();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
