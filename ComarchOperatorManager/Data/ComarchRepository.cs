using System.Data;
using ComarchOperatorManager.Configuration;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Xl;
using Microsoft.Data.SqlClient;

namespace ComarchOperatorManager.Data;

/// <summary>
/// Access to the Comarch ERP XL database. XL-API covers creating an operator and setting
/// his password; the rest (reading lists, the employee link, the e-mail) goes through SQL.
/// Blocked operators and archived employees are filtered out here, once.
/// </summary>
public sealed class ComarchRepository
{
    private readonly string _connectionString;

    public ComarchRepository(AppSettings settings)
    {
        var server = settings.Sql.Server;
        var database = settings.Sql.Database;

        if (string.IsNullOrWhiteSpace(server) || string.IsNullOrWhiteSpace(database))
        {
            var entry = XlDatabaseRegistry.Find(settings.Comarch.Database)
                ?? throw new InvalidOperationException(
                    $"Baza \"{settings.Comarch.Database}\" nie jest zarejestrowana w Comarch ERP XL, " +
                    "a w appsettings.json nie podano serwera i nazwy bazy danych.");

            server = string.IsNullOrWhiteSpace(server) ? entry.Server : server;
            database = string.IsNullOrWhiteSpace(database) ? entry.DatabaseName : database;
        }

        Server = server;
        Database = database;

        _connectionString = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = database,
            UserID = settings.Sql.User,
            Password = settings.Sql.Password,
            ApplicationName = settings.Comarch.ProgramId,
            ConnectTimeout = 15,
            Encrypt = false,
            TrustServerCertificate = true,
        }.ConnectionString;
    }

    public string Server { get; }

    public string Database { get; }

    private async Task<SqlConnection> OpenAsync(CancellationToken token)
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(token).ConfigureAwait(false);
        return connection;
    }

    // ---------------------------------------------------------------- operators

    // Ope_FrSId points either straight at a branch or at the record that attaches the
    // operator to a branch (then the branch is the parent row, FRS_GRONumer).
    private const string OperatorQuery =
        "SELECT  o.Ope_GIDTyp, o.Ope_GIDFirma, o.Ope_GIDNumer, o.Ope_GIDLp, " +
        "        o.Ope_Ident, o.Ope_Nazwisko, o.Ope_Haslo, " +
        "        o.Ope_StaNumer, o.Ope_Zablokowane, " +
        "        s.Sta_Nazwa, fb.FRS_Nazwa, fb.FRS_ID, " +
        "        o.Ope_PrcTyp, o.Ope_PrcFirma, o.Ope_PrcNumer, o.Ope_PrcLp, " +
        "        p.Prc_Akronim, p.Prc_Imie1, p.Prc_Nazwisko, p.Prc_EMail " +
        "FROM        CDN.OpeKarty     o " +
        "LEFT JOIN   CDN.StaKarty     s  ON  s.Sta_GIDTyp   = o.Ope_StaTyp " +
        "                                AND s.Sta_GIDFirma = o.Ope_StaFirma " +
        "                                AND s.Sta_GIDNumer = o.Ope_StaNumer " +
        "LEFT JOIN   CDN.FrmStruktura fs ON  fs.FRS_ID = o.Ope_FrSId " +
        "LEFT JOIN   CDN.FrmStruktura fb ON  fb.FRS_ID = CASE WHEN fs.FRS_GIDTyp = -4272 " +
        "                                                     THEN fs.FRS_ID " +
        "                                                     ELSE fs.FRS_GRONumer END " +
        "LEFT JOIN   CDN.PrcKarty     p  ON  p.Prc_GIDTyp   = o.Ope_PrcTyp " +
        "                                AND p.Prc_GIDFirma = o.Ope_PrcFirma " +
        "                                AND p.Prc_GIDNumer = o.Ope_PrcNumer " +
        "                                AND p.Prc_GIDLp    = o.Ope_PrcLp ";

    public async Task<IReadOnlyList<XlOperator>> GetOperatorsAsync(CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(OperatorQuery + "ORDER BY o.Ope_Ident", connection);

        var result = new List<XlOperator>();
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            result.Add(ReadOperator(reader));

        return result;
    }

    private static XlOperator ReadOperator(SqlDataReader reader)
    {
        var employeeNumber = Value<int>(reader, "Ope_PrcNumer");

        return new XlOperator
        {
            Gid = new Gid(
                Value<short>(reader, "Ope_GIDTyp"),
                Value<int>(reader, "Ope_GIDFirma"),
                Value<int>(reader, "Ope_GIDNumer"),
                Value<short>(reader, "Ope_GIDLp")),
            Acronym = Text(reader, "Ope_Ident") ?? string.Empty,
            FullName = Text(reader, "Ope_Nazwisko") ?? string.Empty,
            PositionId = Value<int>(reader, "Ope_StaNumer"),
            Position = Text(reader, "Sta_Nazwa"),
            Branch = Text(reader, "FRS_Nazwa"),
            BranchId = Value<int>(reader, "FRS_ID"),
            IsArchived = Value<short>(reader, "Ope_Zablokowane") == 1,
            PasswordHash = Text(reader, "Ope_Haslo"),
            EmployeeGid = employeeNumber == 0
                ? null
                : new Gid(
                    Value<short>(reader, "Ope_PrcTyp"),
                    Value<int>(reader, "Ope_PrcFirma"),
                    employeeNumber,
                    Value<short>(reader, "Ope_PrcLp")),
            EmployeeAcronym = Text(reader, "Prc_Akronim"),
            EmployeeFullName = JoinName(Text(reader, "Prc_Imie1"), Text(reader, "Prc_Nazwisko")),
            EmployeeEmail = Text(reader, "Prc_EMail"),
        };
    }

    /// <summary>
    /// Reads the names of the configured position and branch, so the interface can show
    /// "Magazynierzy · Magazyn" instead of raw identifiers. Returns null when a name is missing.
    /// </summary>
    public async Task<(string? Position, string? Branch)> GetTargetNamesAsync(
        int positionId, int branchId, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "SELECT (SELECT TOP 1 s.Sta_Nazwa FROM CDN.StaKarty s WHERE s.Sta_GIDNumer = @PositionId) AS Position, " +
            "       (SELECT TOP 1 f.FRS_Nazwa FROM CDN.FrmStruktura f WHERE f.FRS_ID = @BranchId) AS Branch",
            connection);
        command.Parameters.Add("@PositionId", SqlDbType.Int).Value = positionId;
        command.Parameters.Add("@BranchId", SqlDbType.Int).Value = branchId;

        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        if (!await reader.ReadAsync(token).ConfigureAwait(false))
            return (null, null);

        return (Text(reader, "Position"), Text(reader, "Branch"));
    }

    // ---------------------------------------------------------------- employees

    private const string EmployeeColumns =
        "p.Prc_GIDTyp, p.Prc_GIDFirma, p.Prc_GIDNumer, p.Prc_GIDLp, " +
        "p.Prc_Akronim, p.Prc_Imie1, p.Prc_Nazwisko, p.Prc_EMail ";

    /// <summary>Matches an employee exactly by first and last name.</summary>
    public async Task<IReadOnlyList<Employee>> FindEmployeesByNameAsync(
        string firstName, string lastName, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "SELECT " + EmployeeColumns +
            "FROM CDN.PrcKarty p " +
            "WHERE p.Prc_Archiwalny = 0 " +
            "  AND LTRIM(RTRIM(p.Prc_Imie1)) = @FirstName " +
            "  AND LTRIM(RTRIM(p.Prc_Nazwisko)) = @LastName " +
            "ORDER BY p.Prc_GIDNumer", connection);
        command.Parameters.Add("@FirstName", SqlDbType.VarChar, 30).Value = firstName.Trim();
        command.Parameters.Add("@LastName", SqlDbType.VarChar, 50).Value = lastName.Trim();

        return await ReadEmployeesAsync(command, token).ConfigureAwait(false);
    }

    /// <summary>Searches employees by a fragment of the acronym, first name or last name.</summary>
    public async Task<IReadOnlyList<Employee>> SearchEmployeesAsync(
        string phrase, int limit = 200, CancellationToken token = default)
    {
        phrase = phrase.Trim();

        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "SELECT TOP (@Limit) " + EmployeeColumns +
            "FROM CDN.PrcKarty p " +
            "WHERE p.Prc_Archiwalny = 0 " +
            "  AND (@Phrase = '' " +
            "   OR p.Prc_Akronim  LIKE @Pattern " +
            "   OR p.Prc_Imie1    LIKE @Pattern " +
            "   OR p.Prc_Nazwisko LIKE @Pattern " +
            "   OR (p.Prc_Imie1 + ' ' + p.Prc_Nazwisko) LIKE @Pattern) " +
            "ORDER BY p.Prc_Nazwisko, p.Prc_Imie1", connection);
        command.Parameters.Add("@Limit", SqlDbType.Int).Value = limit;
        command.Parameters.Add("@Phrase", SqlDbType.VarChar, 100).Value = phrase;
        command.Parameters.Add("@Pattern", SqlDbType.VarChar, 102).Value = "%" + phrase + "%";

        return await ReadEmployeesAsync(command, token).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<Employee>> ReadEmployeesAsync(
        SqlCommand command, CancellationToken token)
    {
        var result = new List<Employee>();
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
        {
            result.Add(new Employee
            {
                Gid = new Gid(
                    Value<short>(reader, "Prc_GIDTyp"),
                    Value<int>(reader, "Prc_GIDFirma"),
                    Value<int>(reader, "Prc_GIDNumer"),
                    Value<short>(reader, "Prc_GIDLp")),
                Acronym = Text(reader, "Prc_Akronim") ?? string.Empty,
                FirstName = Text(reader, "Prc_Imie1") ?? string.Empty,
                LastName = Text(reader, "Prc_Nazwisko") ?? string.Empty,
                Email = Text(reader, "Prc_EMail"),
            });
        }

        return result;
    }

    /// <summary>Reads a single employee card, also when it is archived.</summary>
    public async Task<Employee?> GetEmployeeAsync(Gid gid, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "SELECT " + EmployeeColumns +
            "FROM CDN.PrcKarty p " +
            "WHERE p.Prc_GIDTyp = @EmpType AND p.Prc_GIDFirma = @EmpCompany " +
            "  AND p.Prc_GIDNumer = @EmpNumber AND p.Prc_GIDLp = @EmpOrdinal", connection);
        AddGid(command, "Emp", gid);

        var found = await ReadEmployeesAsync(command, token).ConfigureAwait(false);
        return found.Count == 0 ? null : found[0];
    }

    // ---------------------------------------------------------------- writes

    /// <summary>Checks whether the acronym is taken, ignoring the operator being edited.</summary>
    public async Task<bool> AcronymTakenAsync(string acronym, Gid? except = null, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "SELECT TOP 1 1 FROM CDN.OpeKarty " +
            " WHERE Ope_Ident = @Acronym " +
            "   AND (@Number = 0 OR Ope_GIDNumer <> @Number)", connection);
        command.Parameters.Add("@Acronym", SqlDbType.VarChar, 8).Value = acronym.Trim();
        command.Parameters.Add("@Number", SqlDbType.Int).Value = except?.Number ?? 0;

        return await command.ExecuteScalarAsync(token).ConfigureAwait(false) is not null;
    }

    /// <summary>Renames the operator (CDN.OpeKarty.Ope_Ident).</summary>
    public async Task SetAcronymAsync(Gid operatorGid, string acronym, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "DECLARE @zmienione TABLE (Numer int); " +
            "UPDATE CDN.OpeKarty SET Ope_Ident = @Acronym " +
            "OUTPUT inserted.Ope_GIDNumer INTO @zmienione " +
            " WHERE Ope_GIDTyp = @Type AND Ope_GIDFirma = @Company " +
            "   AND Ope_GIDNumer = @Number AND Ope_GIDLp = @Ordinal; " +
            "SELECT COUNT(*) FROM @zmienione;", connection);
        command.Parameters.Add("@Acronym", SqlDbType.VarChar, 8).Value = acronym.Trim().ToUpperInvariant();
        AddGid(command, string.Empty, operatorGid);

        if (await ExecuteCountedAsync(command, token).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Nie znaleziono karty operatora do zmiany akronimu.");
    }

    /// <summary>
    /// Sets the password of an existing operator by writing its hash.
    ///
    /// New operators get their password through XLZmienHaslo, but that function always works
    /// on the operator currently logged on to XL-API and insists on his previous password.
    /// For an operator already in use nobody knows that password, so the hash has to be
    /// written straight to the column. Verified: XL accepts a logon with a password set this
    /// way and rejects a wrong one.
    /// </summary>
    public async Task SetPasswordAsync(Gid operatorGid, string password, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "DECLARE @zmienione TABLE (Numer int); " +
            "UPDATE CDN.OpeKarty " +
            "   SET Ope_Haslo = @Hash, Ope_DataWprowadzeniaHasla = @Date " +
            "OUTPUT inserted.Ope_GIDNumer INTO @zmienione " +
            " WHERE Ope_GIDTyp = @Type AND Ope_GIDFirma = @Company " +
            "   AND Ope_GIDNumer = @Number AND Ope_GIDLp = @Ordinal; " +
            "SELECT COUNT(*) FROM @zmienione;", connection);
        command.Parameters.Add("@Hash", SqlDbType.VarChar, 64).Value = XlPassword.Hash(password);
        command.Parameters.Add("@Date", SqlDbType.Int).Value = ComarchDate.Today();
        AddGid(command, string.Empty, operatorGid);

        if (await ExecuteCountedAsync(command, token).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Nie znaleziono karty operatora do zmiany hasła.");
    }

    /// <summary>
    /// Archives the operator or brings him back, through Ope_Zablokowane. Comarch has no
    /// archive flag on an operator card, so blocking the account stands in for it.
    /// Restoring writes 0 - the value XL itself settles on once an operator logs in.
    /// </summary>
    public async Task SetArchivedAsync(Gid operatorGid, bool archived, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "DECLARE @zmienione TABLE (Numer int); " +
            "UPDATE CDN.OpeKarty SET Ope_Zablokowane = @Blocked " +
            "OUTPUT inserted.Ope_GIDNumer INTO @zmienione " +
            " WHERE Ope_GIDTyp = @Type AND Ope_GIDFirma = @Company " +
            "   AND Ope_GIDNumer = @Number AND Ope_GIDLp = @Ordinal; " +
            "SELECT COUNT(*) FROM @zmienione;", connection);
        command.Parameters.Add("@Blocked", SqlDbType.SmallInt).Value = (short)(archived ? 1 : 0);
        AddGid(command, string.Empty, operatorGid);

        if (await ExecuteCountedAsync(command, token).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Nie znaleziono karty operatora do zmiany archiwizacji.");
    }

    /// <summary>
    /// Points the operator card at an employee card. The reference lives on CDN.OpeKarty
    /// only - one employee can serve any number of operators, so nothing on the employee
    /// side is touched.
    /// </summary>
    public async Task LinkEmployeeAsync(Gid operatorGid, Gid employeeGid, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "DECLARE @zmienione TABLE (Numer int); " +
            "UPDATE CDN.OpeKarty " +
            "   SET Ope_PrcTyp = @EmpType, Ope_PrcFirma = @EmpCompany, " +
            "       Ope_PrcNumer = @EmpNumber, Ope_PrcLp = @EmpOrdinal " +
            "OUTPUT inserted.Ope_GIDNumer INTO @zmienione " +
            " WHERE Ope_GIDTyp = @Type AND Ope_GIDFirma = @Company " +
            "   AND Ope_GIDNumer = @Number AND Ope_GIDLp = @Ordinal; " +
            "SELECT COUNT(*) FROM @zmienione;", connection);
        AddGid(command, string.Empty, operatorGid);
        AddGid(command, "Emp", employeeGid);

        if (await ExecuteCountedAsync(command, token).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Nie znaleziono karty operatora do powiązania.");
    }

    /// <summary>Stores the e-mail address on the employee card (CDN.PrcKarty.Prc_EMail).</summary>
    public async Task SetEmployeeEmailAsync(Gid employeeGid, string email, CancellationToken token = default)
    {
        await using var connection = await OpenAsync(token).ConfigureAwait(false);
        await using var command = new SqlCommand(
            "DECLARE @zmienione TABLE (Numer int); " +
            "UPDATE CDN.PrcKarty " +
            "   SET Prc_EMail = @Email " +
            "OUTPUT inserted.Prc_GIDNumer INTO @zmienione " +
            " WHERE Prc_GIDTyp = @EmpType AND Prc_GIDFirma = @EmpCompany " +
            "   AND Prc_GIDNumer = @EmpNumber AND Prc_GIDLp = @EmpOrdinal; " +
            "SELECT COUNT(*) FROM @zmienione;", connection);
        command.Parameters.Add("@Email", SqlDbType.VarChar, 255).Value = email.Trim();
        AddGid(command, "Emp", employeeGid);

        if (await ExecuteCountedAsync(command, token).ConfigureAwait(false) != 1)
            throw new InvalidOperationException("Nie znaleziono karty pracownika do zapisania adresu e-mail.");
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>
    /// Runs an UPDATE that counts its own rows through an OUTPUT clause. CDN.OpeKarty and
    /// CDN.PrcKarty carry Comarch triggers that flip SET NOCOUNT, so the row count reported
    /// by ExecuteNonQuery cannot be trusted - it depends on which columns the statement
    /// touched and which trigger therefore fired.
    /// </summary>
    private static async Task<int> ExecuteCountedAsync(SqlCommand command, CancellationToken token)
        => Convert.ToInt32(await command.ExecuteScalarAsync(token).ConfigureAwait(false) ?? 0);

    private static void AddGid(SqlCommand command, string prefix, Gid gid)
    {
        command.Parameters.Add($"@{prefix}Type", SqlDbType.SmallInt).Value = (short)gid.Type;
        command.Parameters.Add($"@{prefix}Company", SqlDbType.Int).Value = gid.Company;
        command.Parameters.Add($"@{prefix}Number", SqlDbType.Int).Value = gid.Number;
        command.Parameters.Add($"@{prefix}Ordinal", SqlDbType.SmallInt).Value = (short)gid.Ordinal;
    }

    private static T Value<T>(SqlDataReader reader, string column) where T : struct
    {
        var index = reader.GetOrdinal(column);
        return reader.IsDBNull(index) ? default : reader.GetFieldValue<T>(index);
    }

    private static string? Text(SqlDataReader reader, string column)
    {
        var index = reader.GetOrdinal(column);
        if (reader.IsDBNull(index))
            return null;

        var value = reader.GetString(index).Trim();
        return value.Length == 0 ? null : value;
    }

    private static string? JoinName(string? firstName, string? lastName)
    {
        var full = $"{firstName} {lastName}".Trim();
        return full.Length == 0 ? null : full;
    }
}
