namespace ComarchOperatorManager.Xl;

/// <summary>An XL-API function returned a non-zero result code.</summary>
public sealed class XlApiException(string function, int code, string description)
    : Exception($"{function}: {description} (kod {code})")
{
    public string Function { get; } = function;

    public int Code { get; } = code;

    public string Description { get; } = description;
}
