namespace ComarchOperatorManager.Printing;

/// <summary>WPF measures in units of 1/96 inch - this converts from millimetres.</summary>
public static class Millimeters
{
    private const double UnitsPerMillimeter = 96.0 / 25.4;

    public static double ToUnits(double millimeters) => millimeters * UnitsPerMillimeter;
}
