using System.Collections;
using System.Windows;
using System.Windows.Media;
using QRCoder;

namespace ComarchOperatorManager.Printing;

/// <summary>
/// The badge QR code, generated locally. The previous version of the application downloaded
/// the image from an external service, which required internet access and sent the password out.
/// </summary>
public static class QrGenerator
{
    /// <summary>
    /// Payload: e-mail, TAB, the password hash exactly as Comarch stores it in Ope_Haslo,
    /// then CR. The scanner emulates a keyboard, so TAB moves to the password box and CR
    /// confirms the form.
    /// </summary>
    public static string BuildPayload(string email, string passwordHash) => $"{email}\t{passwordHash}\r";

    /// <summary>
    /// Error correction level M. The payload carries a 64-character hash on top of the
    /// address, so a higher level would push the module size below what a 203 dpi label
    /// printer resolves.
    /// </summary>
    private const QRCodeGenerator.ECCLevel ErrorCorrection = QRCodeGenerator.ECCLevel.M;

    /// <summary>
    /// Draws the code as vector art rather than a bitmap. A bitmap has a fixed module size
    /// that the printer has to rescale, and a non-integer ratio drops or doubles module
    /// columns until the code stops scanning. A drawing is rasterised by the driver at its
    /// own resolution, so the modules stay square on any printer.
    /// </summary>
    public static ImageSource Create(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, ErrorCorrection);

        var matrix = data.ModuleMatrix;
        var size = matrix.Count;

        // The matrix already carries the four-module quiet zone. Painting it white and
        // clipping to the full square keeps that margin inside the drawing bounds - without
        // it Stretch would crop to the dark modules and the code would touch the label edge.
        var bounds = new Rect(0, 0, size, size);

        var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(bounds) };
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(bounds)));
        drawing.Children.Add(new GeometryDrawing(Brushes.Black, null, BuildModules(matrix, size)));
        drawing.Freeze();

        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    /// <summary>
    /// QRCodeData.ModuleMatrix is row-major: matrix[row][column]. Verified against the
    /// library's own bitmap renderer - reading it the other way round produces a mirrored
    /// code that looks plausible but scans as garbage.
    /// </summary>
    private static Geometry BuildModules(IReadOnlyList<BitArray> matrix, int size)
    {
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };

        using (var context = geometry.Open())
        {
            for (var row = 0; row < size; row++)
            {
                var modules = matrix[row];
                var column = 0;

                while (column < size)
                {
                    if (!modules[column])
                    {
                        column++;
                        continue;
                    }

                    // Merge each dark run into one rectangle - fewer figures, and no hairline
                    // seams between neighbouring modules.
                    var start = column;
                    while (column < size && modules[column])
                        column++;

                    context.BeginFigure(new Point(start, row), isFilled: true, isClosed: true);
                    context.LineTo(new Point(column, row), isStroked: false, isSmoothJoin: false);
                    context.LineTo(new Point(column, row + 1), isStroked: false, isSmoothJoin: false);
                    context.LineTo(new Point(start, row + 1), isStroked: false, isSmoothJoin: false);
                }
            }
        }

        geometry.Freeze();
        return geometry;
    }
}
