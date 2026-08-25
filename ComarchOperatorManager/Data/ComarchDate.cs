namespace ComarchOperatorManager.Data;

/// <summary>Comarch stores dates as the number of days since 28.12.1800 (a Clarion legacy).</summary>
public static class ComarchDate
{
    private static readonly DateTime Epoch = new(1800, 12, 28);

    public static int FromDate(DateTime date) => (int)(date.Date - Epoch).TotalDays;

    public static int Today() => FromDate(DateTime.Today);

}
