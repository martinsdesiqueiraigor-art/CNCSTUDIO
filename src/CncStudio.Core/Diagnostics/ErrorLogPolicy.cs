using System.Globalization;

namespace CncStudio.Core.Diagnostics;

/// <summary>
/// DESK-ERROS-01: nomes dos arquivos de registro e quais apagar (os últimos 30 dias, no máximo 20 arquivos), e o filtro que junta o
/// mesmo erro repetido em poucos segundos num aviso só. Só regras; quem lê e grava a pasta é o App.
/// </summary>
public static class ErrorLogPolicy
{
    public const int KeepDays = 30;
    public const int KeepFiles = 20;
    public const string Prefix = "erros-";
    public const string Extension = ".log";

    public static string FileName(DateTime day) => Prefix + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + Extension;

    /// <summary>Data do arquivo pelo nome; null = não é um registro (fica como está).</summary>
    public static DateTime? DayOf(string fileName)
    {
        string name = Path.GetFileName(fileName);
        if (!name.StartsWith(Prefix, StringComparison.Ordinal) || !name.EndsWith(Extension, StringComparison.Ordinal))
        {
            return null;
        }

        string date = name[Prefix.Length..^Extension.Length];
        return DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day) ? day : null;
    }

    /// <summary>Registros a apagar: mais velhos que <see cref="KeepDays"/> dias e, dos que sobram, os mais antigos além de <see cref="KeepFiles"/>.</summary>
    public static IReadOnlyList<string> ToDelete(IEnumerable<string> files, DateTime today)
    {
        var logs = files.Select(f => (File: f, Day: DayOf(f))).Where(x => x.Day is not null).OrderByDescending(x => x.Day).ToList();
        DateTime limit = today.Date.AddDays(-KeepDays);
        var delete = new List<string>();
        int kept = 0;
        foreach ((string file, DateTime? day) in logs)
        {
            if (day < limit || kept >= KeepFiles)
            {
                delete.Add(file);
            }
            else
            {
                kept++;
            }
        }

        return delete;
    }
}

/// <summary>Junta o mesmo erro repetido: dentro de <see cref="Window"/> do último aviso do mesmo erro, não mostra de novo.</summary>
public sealed class ErrorBurstFilter
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(5);
    private string? _last;
    private DateTime _lastAt;

    public bool ShouldShow(string summary, DateTime now)
    {
        bool repeat = summary == _last && now - _lastAt < Window;
        if (repeat)
        {
            return false; // LICENCA-FIX-01 S3: o tempo conta do último aviso mostrado, senão um erro contínuo some de vez
        }

        _last = summary;
        _lastAt = now;
        return true;
    }
}
