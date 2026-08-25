using System.Windows;
using System.Windows.Input;
using ComarchOperatorManager.ViewModels;

namespace ComarchOperatorManager.Views;

public partial class EmployeePickerWindow : Window
{
    private readonly EmployeePickerViewModel _model;

    public EmployeePickerWindow(EmployeePickerViewModel model)
    {
        InitializeComponent();

        _model = model;
        DataContext = model;

        model.Confirmed += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        Loaded += (_, _) => SearchField.Focus();
    }

    private void List_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_model.ConfirmCommand.CanExecute(null))
            _model.ConfirmCommand.Execute(null);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
