using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using cdn_api;
using ComarchOperatorManager.Configuration;

namespace ComarchOperatorManager.Xl;

/// <summary>Identifier of an object in Comarch ERP XL (GID).</summary>
public readonly record struct Gid(int Type, int Company, int Number, int Ordinal)
{
    public bool IsEmpty => Number == 0;

    public override string ToString() => $"{Type}/{Company}/{Number}/{Ordinal}";
}

/// <summary>
/// An XL-API session. Every native call goes through a dedicated STA thread
/// (<see cref="XlApiThread"/>), so the class is safe to use from the UI thread.
/// </summary>
public sealed class XlSession : IDisposable
{
    private readonly XlApiThread _thread = new();
    private readonly ComarchSettings _settings;
    private int _sessionId;
    private bool _closed;

    private XlSession(ComarchSettings settings)
    {
        _settings = settings;
        Operator = settings.Operator.ToUpperInvariant();
    }

    /// <summary>Acronym of the operator the session runs on.</summary>
    public string Operator { get; }

    /// <summary>Comarch database alias the session is connected to.</summary>
    public string Database => _settings.Database;

    public int SessionId => _sessionId;

    /// <summary>Comarch installation the native library was loaded from.</summary>
    public string XlFolder { get; private set; } = string.Empty;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDllDirectory(string lpPathName);

    public static async Task<XlSession> LogOnAsync(ComarchSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.Operator);

        var session = new XlSession(settings);
        try
        {
            await session._thread.Run(() =>
            {
                session.PrepareLibraryPath();
                session._sessionId = session.LogOn(session.Operator, settings.Password);
            }).ConfigureAwait(false);

            return session;
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    /// <summary>Runs XLLogin and returns the new session id. Must be called on the XL thread.</summary>
    private int LogOn(string operatorAcronym, string password)
    {
        var request = new XLLoginInfo_20251
        {
            Wersja = _settings.ApiVersion,
            ProgramID = Truncate(_settings.ProgramId, 40),
            Baza = Truncate(_settings.Database, 20),
            OpeIdent = Truncate(operatorAcronym, 8),
            OpeHaslo = Truncate(password, 8),
            TrybWsadowy = 1,          // no dialogs - failures come back as a code
            UtworzWlasnaSesje = 1,    // do not attach to a running CDNXL.exe
            Winieta = -1,             // no splash screen
            TrybNaprawy = 1,          // do not delete "red" documents on logon
        };

        var sessionId = 0;
        var code = cdn_api.cdn_api.XLLogin(request, ref sessionId);

        // 0 = OK, 2 = operator already logged on from this machine (the session is still created).
        if ((code != 0 && code != 2) || sessionId == 0)
            throw new XlApiException("XLLogin", code, XlResultCodes.Logon(code));

        return sessionId;
    }

    /// <summary>
    /// Points the loader at the Comarch installation. Only the managed shim ships with this
    /// application; the native cdn_api.dll depends on the rest of XL and has to be loaded
    /// from there.
    /// </summary>
    private void PrepareLibraryPath()
    {
        XlFolder = ComarchInstallation.Locate(_settings.XlPath);
        SetDllDirectory(XlFolder);
    }

    /// <summary>
    /// Creates a new operator card (XLNowyOperator) and returns its GID. The XLOperatorInfo
    /// structure has no separate field for the first name - Comarch keeps "First Last"
    /// together in Ope_Nazwisko.
    /// </summary>
    public Task<Gid> CreateOperatorAsync(string acronym, string fullName, int branchId, int positionId)
    {
        EnsureOpen();

        return _thread.Run(() =>
        {
            var request = new XLOperatorInfo_20251
            {
                Wersja = _settings.ApiVersion,
                Akronim = Truncate(acronym, 8),
                Nazwisko = Truncate(fullName, 30),
                FrmId = branchId,
                StanowiskoId = positionId,
            };

            var code = cdn_api.cdn_api.XLNowyOperator(_sessionId, request);
            if (code != 0)
                throw new XlApiException("XLNowyOperator", code, XlResultCodes.NewOperator(code));

            return new Gid(request.GIDTyp, request.GIDFirma, request.GIDNumer, request.GIDLp);
        });
    }

    /// <summary>
    /// Sets the password of a freshly created operator. XLZmienHaslo always works on the
    /// operator currently logged on to XL-API, so the only way in is to drop our session,
    /// log on as that operator (his password is still empty), change it, and log back on.
    /// </summary>
    public Task SetNewOperatorPasswordAsync(string acronym, string password)
    {
        EnsureOpen();

        return _thread.Run(() =>
        {
            var previousSession = _sessionId;
            _sessionId = 0;
            cdn_api.cdn_api.XLLogout(previousSession);

            Exception? failure = null;
            try
            {
                var temporarySession = LogOn(acronym, string.Empty);
                try
                {
                    var request = new XLZmianaHaslaInfo_20251
                    {
                        Wersja = _settings.ApiVersion,
                        StareHaslo = string.Empty,
                        NoweHaslo = Truncate(password, 16),
                    };

                    var code = cdn_api.cdn_api.XLZmienHaslo(request);
                    if (code != 0)
                        throw new XlApiException("XLZmienHaslo", code, XlResultCodes.ChangePassword(code));
                }
                finally
                {
                    cdn_api.cdn_api.XLLogout(temporarySession);
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            // Whatever happened above, our own session has to come back. Restoring it inside a
            // finally block would let a failure here replace the real error with a misleading
            // one, so it is handled separately and reported as what it is: the application can
            // no longer talk to XL-API and has to be restarted.
            try
            {
                _sessionId = LogOn(Operator, _settings.Password);
            }
            catch (Exception restoreFailure)
            {
                throw new InvalidOperationException(
                    $"Nie udało się wrócić na sesję operatora {Operator} po zmianie hasła " +
                    $"({restoreFailure.Message}). Uruchom aplikację ponownie.",
                    failure ?? restoreFailure);
            }

            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        });
    }

    private void EnsureOpen()
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        if (_sessionId == 0)
            throw new InvalidOperationException("Sesja XL-API nie jest zalogowana.");
    }

    /// <summary>Truncates a value to the length of the matching CSTRING(n+1) field in XL-API.</summary>
    private static string Truncate(string? text, int max)
    {
        text ??= string.Empty;
        return text.Length <= max ? text : text[..max];
    }

    public void Dispose()
    {
        if (_closed)
            return;
        _closed = true;

        if (_sessionId != 0)
        {
            var id = _sessionId;
            _sessionId = 0;
            try { _thread.Run(() => cdn_api.cdn_api.XLLogout(id)).Wait(TimeSpan.FromSeconds(15)); }
            catch { /* a failed logout during shutdown changes nothing anymore */ }
        }

        _thread.Dispose();
    }
}
