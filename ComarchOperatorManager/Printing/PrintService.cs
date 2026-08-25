using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ComarchOperatorManager.Configuration;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Views;

namespace ComarchOperatorManager.Printing;

/// <summary>
/// Prints badge labels. Instead of Crystal Reports (which does not run on modern .NET)
/// the label is drawn directly by WPF.
/// </summary>
public sealed class PrintService(LabelSettings settings)
{
    public double WidthMm => settings.WidthMm;

    public double HeightMm => settings.HeightMm;

    public static IReadOnlyList<string> GetPrinters()
    {
        using var server = new LocalPrintServer();
        return server
            .GetPrintQueues([EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections])
            .Select(queue =>
            {
                using (queue) { return queue.FullName; }
            })
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static string? GetDefaultPrinter()
    {
        try
        {
            using var queue = LocalPrintServer.GetDefaultPrintQueue();
            return queue.FullName;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Builds the badge for an operator, measured for the configured label.</summary>
    public BadgeModel CreateBadge(XlOperator operatorCard)
        => BadgeModel.Create(operatorCard, BadgeLayout.For(settings, operatorCard.Acronym));

    /// <summary>Builds the label visual, ready for printing and for the on-screen preview.</summary>
    public FrameworkElement BuildLabel(BadgeModel model)
    {
        // The view sizes itself from the layout, so it already covers the whole label -
        // no Viewbox, and therefore nothing that could stretch the QR out of square.
        var badge = new BadgeView { DataContext = model };

        var size = new Size(model.Layout.Width, model.Layout.Height);
        badge.Measure(size);
        badge.Arrange(new Rect(size));
        badge.UpdateLayout();

        return badge;
    }

    public void Print(BadgeModel model, string printerName, int copies = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);

        using var server = new LocalPrintServer();
        using var queue = FindQueue(server, printerName);

        var dialog = new PrintDialog
        {
            PrintQueue = queue,
            PrintTicket = BuildTicket(queue),
        };

        for (var copy = 0; copy < copies; copy++)
            dialog.PrintVisual(BuildLabel(model), $"Identyfikator {model.Acronym}");
    }

    private static PrintQueue FindQueue(LocalPrintServer server, string name)
    {
        try
        {
            return server.GetPrintQueue(name);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Nie znaleziono drukarki \"{name}\".", ex);
        }
    }

    /// <summary>
    /// Sets the media size to the label dimensions. Label printer drivers can be picky -
    /// when the setting is rejected we fall back to the driver default.
    /// </summary>
    private PrintTicket BuildTicket(PrintQueue queue)
    {
        var ticket = queue.UserPrintTicket ?? queue.DefaultPrintTicket ?? new PrintTicket();

        try
        {
            ticket.PageMediaSize = new PageMediaSize(
                Millimeters.ToUnits(settings.WidthMm),
                Millimeters.ToUnits(settings.HeightMm));
            ticket.PageOrientation = PageOrientation.Portrait;
            ticket.PageBorderless = PageBorderless.Borderless;
        }
        catch
        {
            // stay with the driver settings
        }

        return ticket;
    }
}
