using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ComarchOperatorManager.Configuration;

namespace ComarchOperatorManager.Printing;

/// <summary>
/// Measurements of one badge, worked out for the configured label size and the acronym
/// that goes on it.
///
/// The layout is computed rather than drawn once and scaled: the QR has to stay square on
/// any label proportions (a squashed symbol is what stops scanners reading it), while the
/// text column takes whatever width is left. Scaling a fixed design would either distort
/// the code or leave part of the label unused.
/// </summary>
public sealed class BadgeLayout
{
    private static readonly FontFamily Font = new("Segoe UI");

    private static readonly Typeface BoldFace =
        new(Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private BadgeLayout(double width, double height)
    {
        Width = width;
        Height = height;
    }

    public double Width { get; private init; }

    public double Height { get; private init; }

    public Thickness Padding { get; private init; }

    /// <summary>Side of the QR square - the full inner height of the label.</summary>
    public double QrSide { get; private init; }

    /// <summary>Gap between the text column and the code.</summary>
    public Thickness TextMargin { get; private init; }

    public double AcronymFontSize { get; private init; }

    public double NameFontSize { get; private init; }

    /// <summary>Two lines of the name at most - anything longer is trimmed.</summary>
    public double NameMaxHeight { get; private init; }

    public static BadgeLayout For(LabelSettings settings, string acronym)
    {
        var width = Millimeters.ToUnits(settings.WidthMm);
        var height = Millimeters.ToUnits(settings.HeightMm);

        var padding = Millimeters.ToUnits(1.6);
        var gap = Millimeters.ToUnits(1.6);

        // The code fills the height, but never so much that the name has nowhere to go.
        var qrSide = Math.Min(height - 2 * padding, width * 0.55);
        var textWidth = width - 2 * padding - gap - qrSide;

        // Big enough to read across the warehouse, but measured against the acronym that is
        // actually being printed - guessing from the character count trimmed the long ones.
        var acronymFontSize = FitToWidth(acronym, textWidth, height * 0.17);
        var nameFontSize = acronymFontSize * 0.62;

        return new BadgeLayout(width, height)
        {
            Padding = new Thickness(padding),
            QrSide = qrSide,
            TextMargin = new Thickness(0, 0, gap, 0),
            AcronymFontSize = acronymFontSize,
            NameFontSize = nameFontSize,
            NameMaxHeight = nameFontSize * 2.8,
        };
    }

    /// <summary>Largest size at which the text still fits the column, capped at <paramref name="maximum"/>.</summary>
    private static double FitToWidth(string text, double availableWidth, double maximum)
    {
        if (string.IsNullOrWhiteSpace(text) || availableWidth <= 0)
            return maximum;

        const double probeSize = 20;
        var probe = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            BoldFace,
            probeSize,
            Brushes.Black,
            pixelsPerDip: 1.0);

        if (probe.Width <= 0)
            return maximum;

        // 0.98 keeps it off the exact boundary, where rounding still shows an ellipsis.
        var fitting = probeSize * availableWidth * 0.98 / probe.Width;
        return Math.Min(maximum, fitting);
    }
}
