using System.Windows;
using ComarchOperatorManager.ViewModels;

namespace ComarchOperatorManager.Views;

public partial class EditOperatorWindow : Window
{
    public EditOperatorWindow(EditOperatorViewModel model)
    {
        InitializeComponent();
        DataContext = model;

        model.Finished += (_, _) =>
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
