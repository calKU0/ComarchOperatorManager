using System.Windows;
using System.Windows.Media;

namespace ComarchOperatorManager.Views;

public enum MessageKind
{
    Info,
    Success,
    Warning,
    Error,
    Question,
}

public partial class MessageWindow : Window
{
    private MessageWindow() => InitializeComponent();

    /// <summary>Informational message, optionally with a summary of the steps taken.</summary>
    public static void Show(
        Window? owner,
        MessageKind kind,
        string title,
        string? body = null,
        IEnumerable<string>? bullets = null)
        => Build(owner, kind, title, body, bullets, "OK", null).ShowDialog();

    /// <summary>Yes/no question. Returns true when the user confirmed.</summary>
    public static bool Confirm(
        Window? owner,
        string title,
        string body,
        string confirmText = "Tak",
        string cancelText = "Anuluj")
        => Build(owner, MessageKind.Question, title, body, null, confirmText, cancelText).ShowDialog() == true;

    public static void ShowError(Window? owner, string title, Exception exception)
        => Show(owner, MessageKind.Error, title, exception.Message);

    private static MessageWindow Build(
        Window? owner,
        MessageKind kind,
        string title,
        string? body,
        IEnumerable<string>? bullets,
        string okText,
        string? cancelText)
    {
        var window = new MessageWindow
        {
            Owner = owner ?? Application.Current?.Windows
                .OfType<Window>()
                .FirstOrDefault(w => w.IsActive),
        };

        window.Title = title;
        window.HeadlineText.Text = title;
        window.KindLabel.Text = Subtitle(kind);
        window.KindStrip.Background = window.SurfaceBrush(kind);
        window.HeadlineText.Foreground = window.ForegroundBrush(kind);
        window.KindLabel.Foreground = window.ForegroundBrush(kind);

        window.MessageText.Text = body ?? string.Empty;
        window.MessageText.Visibility = string.IsNullOrWhiteSpace(body)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var items = bullets?.ToList() ?? [];
        window.BulletList.ItemsSource = items;
        window.BulletList.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        window.OkButton.Content = okText;
        if (cancelText is not null)
        {
            window.CancelButton.Content = cancelText;
            window.CancelButton.Visibility = Visibility.Visible;
        }

        if (window.Owner is null)
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        return window;
    }

    private static string Subtitle(MessageKind kind) => kind switch
    {
        MessageKind.Success => "Gotowe",
        MessageKind.Warning => "Uwaga",
        MessageKind.Error => "Błąd",
        MessageKind.Question => "Potwierdzenie",
        _ => "Informacja",
    };

    private Brush SurfaceBrush(MessageKind kind) => (Brush)FindResource(kind switch
    {
        MessageKind.Success => "SuccessSurface",
        MessageKind.Warning => "WarningSurface",
        MessageKind.Error => "DangerSurface",
        _ => "AccentSurface",
    });

    private Brush ForegroundBrush(MessageKind kind) => (Brush)FindResource(kind switch
    {
        MessageKind.Success => "Success",
        MessageKind.Warning => "Warning",
        MessageKind.Error => "Danger",
        _ => "Accent",
    });

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
