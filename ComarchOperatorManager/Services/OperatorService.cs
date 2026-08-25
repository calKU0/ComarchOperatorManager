using ComarchOperatorManager.Data;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Xl;

namespace ComarchOperatorManager.Services;

/// <summary>What an operation did and what still needs a human - shown as the summary dialog.</summary>
public sealed class OperatorResult
{
    public required Gid Gid { get; init; }

    public required string Acronym { get; set; }

    public required string FullName { get; init; }

    public Employee? Employee { get; set; }

    public List<string> Steps { get; } = [];

    public List<string> Warnings { get; } = [];

    public bool IsClean => Warnings.Count == 0;

    public bool DidNothing => Steps.Count == 0 && Warnings.Count == 0;
}

/// <summary>
/// Creating and editing operators. XL-API makes the card and sets the password of a brand new
/// operator; everything else (employee link, e-mail, rename, archiving) goes through SQL
/// because XL-API does not expose it.
/// </summary>
public sealed class OperatorService(
    ComarchRepository repository,
    XlSession xl,
    NewOperatorTarget target)
{
    // ---------------------------------------------------------------- create

    public async Task<OperatorResult> CreateAsync(
        NewOperatorRequest request, CancellationToken token = default)
    {
        // 1. The operator card.
        var gid = await xl
            .CreateOperatorAsync(request.Acronym, request.FullName, target.BranchId, target.PositionId)
            .ConfigureAwait(false);

        var result = new OperatorResult
        {
            Gid = gid,
            Acronym = request.Acronym,
            FullName = request.FullName,
        };
        result.Steps.Add($"Założono operatora {request.Acronym} " +
                         $"na stanowisku {target.PositionName}, w centrum {target.BranchName}.");

        // 2. Password - XLZmienHaslo works on the logged-on operator, so the session is
        //    briefly switched over to the new account and back.
        try
        {
            await xl.SetNewOperatorPasswordAsync(request.Acronym, request.Password).ConfigureAwait(false);
            result.Steps.Add("Ustawiono hasło operatora.");
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Nie udało się ustawić hasła: {ex.Message}");
        }

        // 3. Link to the employee card.
        var employee = await ResolveEmployeeAsync(request, result, token).ConfigureAwait(false);
        if (employee is null)
            return result;

        result.Employee = employee;

        try
        {
            await repository.LinkEmployeeAsync(gid, employee.Gid, token).ConfigureAwait(false);
            result.Steps.Add($"Powiązano z pracownikiem {employee.Caption}.");
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Nie udało się powiązać z pracownikiem {employee.Caption}: {ex.Message}");
            return result;
        }

        // 4. E-mail on the employee card - it also goes into the badge QR, so it is required.
        await SaveEmailAsync(employee, request.Email, result, token).ConfigureAwait(false);

        return result;
    }

    private async Task<Employee?> ResolveEmployeeAsync(
        NewOperatorRequest request, OperatorResult result, CancellationToken token)
    {
        if (request.SelectedEmployee is { } picked)
            return picked;

        var candidates = await repository
            .FindEmployeesByNameAsync(request.FirstName, request.LastName, token)
            .ConfigureAwait(false);

        switch (candidates.Count)
        {
            case 0:
                result.Warnings.Add(
                    $"Nie znaleziono pracownika \"{request.FullName}\" - operator został założony bez powiązania, " +
                    "więc nie zapisano też adresu e-mail i identyfikatora nie da się wydrukować.");
                return null;

            case 1:
                return candidates[0];

            default:
                result.Warnings.Add(
                    $"Do \"{request.FullName}\" pasuje {candidates.Count} kart pracownika " +
                    $"({string.Join(", ", candidates.Select(e => e.Acronym))}) - wskaż pracownika ręcznie.");
                return null;
        }
    }

    // ---------------------------------------------------------------- edit

    /// <summary>
    /// Applies only the fields that differ from the card, so reopening the form and pressing
    /// save without touching anything writes nothing.
    /// </summary>
    public async Task<OperatorResult> UpdateAsync(
        XlOperator current, EditOperatorRequest request, CancellationToken token = default)
    {
        var acronym = request.Acronym.Trim().ToUpperInvariant();

        // Starts as the acronym on the card and only moves on once the rename really lands -
        // the caller uses it to find the row again, and a refused rename must not lose it.
        var result = new OperatorResult
        {
            Gid = current.Gid,
            Acronym = current.Acronym,
            FullName = current.FullName,
            Employee = request.Employee,
        };

        // 1. Acronym.
        if (!string.Equals(acronym, current.Acronym, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                if (await repository.AcronymTakenAsync(acronym, current.Gid, token).ConfigureAwait(false))
                {
                    result.Warnings.Add($"Akronim {acronym} jest już zajęty - identyfikator pozostał bez zmian.");
                }
                else
                {
                    await repository.SetAcronymAsync(current.Gid, acronym, token).ConfigureAwait(false);
                    result.Acronym = acronym;
                    result.Steps.Add($"Zmieniono identyfikator z {current.Acronym} na {acronym}.");
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add($"Nie udało się zmienić identyfikatora: {ex.Message}");
            }
        }

        // 2. Password - only when a new one was typed in.
        if (!string.IsNullOrEmpty(request.Password))
        {
            try
            {
                await repository.SetPasswordAsync(current.Gid, request.Password, token).ConfigureAwait(false);
                result.Steps.Add("Zmieniono hasło operatora.");
            }
            catch (Exception ex)
            {
                result.Warnings.Add($"Nie udało się zmienić hasła: {ex.Message}");
            }
        }

        // 3. Employee link.
        var employee = request.Employee;
        var relinked = false;

        if (employee is not null && employee.Gid.Number != (current.EmployeeGid?.Number ?? 0))
        {
            try
            {
                await repository.LinkEmployeeAsync(current.Gid, employee.Gid, token).ConfigureAwait(false);
                result.Steps.Add(current.HasEmployee
                    ? $"Zmieniono pracownika na {employee.Caption}."
                    : $"Powiązano z pracownikiem {employee.Caption}.");
                relinked = true;
            }
            catch (Exception ex)
            {
                result.Warnings.Add($"Nie udało się powiązać z pracownikiem {employee.Caption}: {ex.Message}");
                employee = null;
            }
        }

        // 4. E-mail on whichever employee card the operator now points at. The address to
        //    compare against comes from the card we ended up on - the Employee handed in by
        //    the form was read before any of this ran, so its e-mail may already be stale.
        if (employee is not null && request.Email is { Length: > 0 } email)
        {
            var storedEmail = relinked ? employee.Email : current.EmployeeEmail;

            if (!string.Equals(email.Trim(), storedEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
                await SaveEmailAsync(employee, email, result, token).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>Archives the operator or brings him back.</summary>
    public async Task SetArchivedAsync(Gid operatorGid, bool archived, CancellationToken token = default)
        => await repository.SetArchivedAsync(operatorGid, archived, token).ConfigureAwait(false);

    // ---------------------------------------------------------------- shared

    private async Task SaveEmailAsync(
        Employee employee, string? email, OperatorResult result, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(email))
            return;

        try
        {
            await repository.SetEmployeeEmailAsync(employee.Gid, email, token).ConfigureAwait(false);
            result.Steps.Add($"Zapisano e-mail {email.Trim()} na karcie pracownika.");
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Nie udało się zapisać adresu e-mail: {ex.Message}");
        }
    }
}
