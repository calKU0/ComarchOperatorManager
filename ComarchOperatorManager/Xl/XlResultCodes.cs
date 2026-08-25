namespace ComarchOperatorManager.Xl;

/// <summary>Descriptions of the codes returned by XL-API, per the XLAPI documentation.</summary>
public static class XlResultCodes
{
    public static string Logon(int code) => code switch
    {
        0 => "Logowanie powiodło się.",
        2 => "Operator jest już zalogowany z tego komputera.",
        3 => "Operator jest już zalogowany z innego komputera i nie ma prawa do wielokrotnego logowania.",
        5 => "Praca terminalowa: nie usunięto istniejących sesji operatora.",
        1 => "Inicjalizacja XL-API nie powiodła się.",
        61 => "Błąd zakładania nowej sesji.",
        -1 => "Niepoprawna wersja XL-API.",
        -2 => "Błąd otwarcia pliku log.",
        -3 => "Nie podano nazwy programu (ProgramID).",
        -4 => "Konto operatora jest zablokowane.",
        -5 => "Nieprawidłowe hasło.",
        -6 => "Nie podano hasła lub nie znaleziono operatora.",
        -7 => "Baza nie jest zarejestrowana w systemie Comarch ERP XL.",
        -8 => "Nie podano nazwy bazy.",
        -9 => "Operator nie jest podpięty do żadnego centrum struktury firmy.",
        _ => "Nieznany błąd logowania.",
    };

    public static string ChangePassword(int code) => code switch
    {
        0 => "Hasło zostało zmienione.",
        2 => "Nieprawidłowe dotychczasowe hasło operatora.",
        3 => "Hasło jest zbyt długie.",
        4 => "Hasło nie spełnia polityki haseł ustawionej w Comarchu.",
        5 => "Nowe hasło jest takie samo jak poprzednie.",
        -1 => "XL-API nie zostało aktywowane lub błędna wersja API.",
        _ => "Nieznany błąd zmiany hasła.",
    };

    public static string NewOperator(int code) => code switch
    {
        0 => "Operator został założony.",
        1 => "Błąd zapisu do bazy.",
        2 => "Błąd zakładania transakcji.",
        102 => "Nie podano lub nie znaleziono centrum struktury firmy (FrmId).",
        240 => "Nie podano identyfikatora (akronimu) operatora.",
        241 => "Nie podano lub nie znaleziono stanowiska (StanowiskoId).",
        242 => "Operator o podanym akronimie już istnieje.",
        -1 => "XL-API nie zostało aktywowane lub błędna wersja API.",
        _ => "Nieznany błąd zakładania operatora.",
    };
}
