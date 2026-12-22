using System.Globalization;
using System.Text;

namespace CncStudio.Core.Generators;

/// <summary>Como o programa gerado chama o ciclo: tudo calculado (G-code simples) ou G65 com a macro junto.</summary>
public enum GeneratorOutput
{
    /// <summary>Cada posição e passe escritos (ciclo de furação ou G01); roda sem macro instalada no controle.</summary>
    Plain,

    /// <summary>
    /// O próprio controle calcula. Fanuc: chamada G65 P90xx seguida da macro no mesmo arquivo (precisa de macro B).
    /// Siemens: dados em parâmetros R no começo do programa.
    /// </summary>
    MacroCall,
}

/// <summary>Um campo do formulário do gerador.</summary>
/// <param name="Id">Identificador estável (é também a letra do G65 quando o campo vira argumento).</param>
/// <param name="Label">Texto do campo, em português.</param>
/// <param name="Unit">Unidade (mm, graus, rpm…); vazio se não tem.</param>
/// <param name="Default">Valor inicial do formulário.</param>
/// <param name="Min">Menor valor aceito.</param>
/// <param name="Max">Maior valor aceito.</param>
/// <param name="IsInteger">O valor precisa ser inteiro.</param>
/// <param name="Hint">Ajuda curta sob o campo.</param>
public sealed record GeneratorParameter(string Id, string Label, string Unit, double Default, double Min, double Max, bool IsInteger = false, string Hint = "");

/// <summary>Um campo de texto do formulário (ex.: a frase a gravar).</summary>
/// <param name="Id">Identificador estável.</param>
/// <param name="Label">Texto do campo, em português.</param>
/// <param name="Default">Valor inicial.</param>
/// <param name="MaxLength">Máximo de caracteres.</param>
/// <param name="Hint">Ajuda curta sob o campo.</param>
public sealed record GeneratorTextParameter(string Id, string Label, string Default, int MaxLength, string Hint = "");

/// <summary>Resultado de gerar: o texto do programa ou a lista de problemas dos valores informados.</summary>
public sealed record GeneratorResult(string Program, IReadOnlyList<string> Errors)
{
    public bool Ok => Errors.Count == 0;
}

/// <summary>
/// Gerador de programa a partir de um formulário. Cada gerador sabe validar os valores, escrever o programa
/// pronto (<see cref="GeneratorOutput.Plain"/>) e a versão calculada no controle (<see cref="GeneratorOutput.MacroCall"/>).
/// A prévia 3D é o próprio programa gerado passando pelo analisador e pelo simulador do editor.
/// </summary>
public abstract class ProgramGenerator
{
    public abstract string Id { get; }

    public abstract string Title { get; }

    public abstract string Description { get; }

    public abstract IReadOnlyList<GeneratorParameter> Parameters { get; }

    /// <summary>Campos de texto do formulário (a maioria dos geradores não tem).</summary>
    public virtual IReadOnlyList<GeneratorTextParameter> TextParameters => [];

    /// <summary>Se o gerador também sabe escrever a versão calculada no controle (senão a tela só oferece o programa pronto).</summary>
    public virtual bool SupportsMacro => true;

    /// <summary>Valores iniciais do formulário.</summary>
    public IReadOnlyDictionary<string, double> Defaults => Parameters.ToDictionary(p => p.Id, p => p.Default);

    /// <summary>Confere cada valor contra a faixa do campo e as regras do gerador; devolve as mensagens (vazio = ok).</summary>
    public IReadOnlyList<string> Validate(IReadOnlyDictionary<string, double> values)
    {
        values = WithDefaultTop(values);
        List<string> errors = [];
        foreach (GeneratorParameter p in Parameters)
        {
            if (!values.TryGetValue(p.Id, out double v) || double.IsNaN(v) || double.IsInfinity(v))
            {
                errors.Add($"{p.Label}: informe um número.");
            }
            else if (v < p.Min || v > p.Max)
            {
                errors.Add($"{p.Label}: precisa estar entre {Fmt(p.Min)} e {Fmt(p.Max)}{Unit(p)}.");
            }
            else if (p.IsInteger && Math.Abs(v - Math.Round(v)) > 1e-9)
            {
                errors.Add($"{p.Label}: precisa ser um número inteiro.");
            }
        }

        if (errors.Count == 0)
        {
            errors.AddRange(ValidateRules(values));
        }

        return errors;
    }

    public GeneratorResult Generate(IReadOnlyDictionary<string, double> values, GeneratorOutput output, GeneratorControl control = GeneratorControl.Fanuc) =>
        Generate(values, TextParameters.ToDictionary(t => t.Id, t => t.Default), output, control);

    /// <summary>Gera com os campos numéricos e os de texto.</summary>
    public GeneratorResult Generate(IReadOnlyDictionary<string, double> values, IReadOnlyDictionary<string, string> texts, GeneratorOutput output, GeneratorControl control = GeneratorControl.Fanuc)
    {
        values = WithDefaultTop(values);
        List<string> errors = [.. Validate(values)];
        if (errors.Count == 0)
        {
            errors.AddRange(ValidateTexts(values, texts));
        }

        return errors.Count > 0 ? new GeneratorResult("", errors) : new GeneratorResult(BuildWithTexts(values, texts, output, control), []);
    }

    /// <summary>Confere os campos de texto (só os geradores que têm texto usam).</summary>
    protected virtual IEnumerable<string> ValidateTexts(IReadOnlyDictionary<string, double> values, IReadOnlyDictionary<string, string> texts) => [];

    /// <summary>Escreve o programa com os textos; por padrão ignora os textos.</summary>
    protected virtual string BuildWithTexts(IReadOnlyDictionary<string, double> values, IReadOnlyDictionary<string, string> texts, GeneratorOutput output, GeneratorControl control) =>
        Build(values, output, control);

    /// <summary>Valores salvos antes do Z inicial existir não trazem o "W": vale o padrão (topo em Z0).</summary>
    private IReadOnlyDictionary<string, double> WithDefaultTop(IReadOnlyDictionary<string, double> values)
    {
        if (values.ContainsKey("W") || Parameters.All(p => p.Id != "W"))
        {
            return values;
        }

        Dictionary<string, double> copy = new(values) { ["W"] = Parameters.First(p => p.Id == "W").Default };
        return copy;
    }

    /// <summary>Regras entre campos (ex.: bolsão maior que a fresa); os campos já passaram pela faixa.</summary>
    protected abstract IEnumerable<string> ValidateRules(IReadOnlyDictionary<string, double> values);

    protected abstract string Build(IReadOnlyDictionary<string, double> values, GeneratorOutput output, GeneratorControl control);

    /// <summary>Texto da macro B (mesmo arquivo de samples/macros/geradores, embutido no Core).</summary>
    protected static string MacroText(string fileName)
    {
        var assembly = typeof(ProgramGenerator).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream("Macro." + fileName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Macro embutida não encontrada: {fileName}");
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n").Trim();
    }

    /// <summary>Medida para o comentário da ferramenta ("10", "6.35").</summary>
    protected static string Whole(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Rodapé, fecha o arquivo e devolve o texto.</summary>
    private protected static string Finish(ProgramWriter nc)
    {
        nc.Footer();
        if (nc is FanucProgramWriter)
        {
            nc.Raw("%");
        }

        return nc.ToString();
    }

    /// <summary>Fanuc: chamada G65 com as palavras na ordem dada, seguida do rodapé e da macro embutida (programa único).</summary>
    private protected static string MacroProgram(ProgramWriter nc, int macro, string macroFile, params (char Letter, double Value)[] words)
    {
        nc.Line($"G65 P{macro}", words);
        nc.Footer();
        nc.Raw("");
        nc.Raw(MacroText(macroFile).Trim('%').Trim());
        nc.Raw("%");
        return nc.ToString();
    }

    private const string ProgramMark = "; --- PROGRAMA ---";

    /// <summary>
    /// Siemens: dados em parâmetros R no começo, conferência e programa calculado no controle, num arquivo só. O modelo
    /// (samples/macros/geradores/siemens) traz os dados com {Id} no lugar do valor; aqui entram os valores, o cabeçalho e a parada
    /// por parâmetro inválido, que vem antes de qualquer movimento.
    /// </summary>
    private protected static string SiemensParametric(string title, string file, IReadOnlyDictionary<string, double> values, string toolNote)
    {
        string text = MacroText(file);
        foreach ((string id, double value) in values)
        {
            text = text.Replace("{" + id + "}", Whole(value), StringComparison.Ordinal);
        }

        int program = text.IndexOf(ProgramMark, StringComparison.Ordinal);
        var nc = new SiemensProgramWriter();
        nc.Title(title);
        nc.Raw(text[..program].Trim());
        nc.Raw("GOTOF INICIO");
        nc.Raw("ERRO:");
        nc.Raw("MSG(\"PARAMETRO INVALIDO\")");
        nc.Raw("M0");
        nc.Raw("GOTOF FIM");
        nc.Raw(ProgramMark);
        nc.Raw("INICIO:");
        nc.Start((int)Math.Round(values["T"]), values["S"], toolNote);
        nc.Raw(text[(program + ProgramMark.Length)..].Trim());
        nc.Raw("G0 Z50");
        nc.Raw("M5");
        nc.Raw("FIM:");
        nc.Raw("M30");
        return nc.ToString();
    }

    /// <summary>Gira o ponto (u, v) pelo ângulo (graus) e soma ao centro (cx, cy).</summary>
    protected static (double X, double Y) Rotate(double cx, double cy, double u, double v, double degrees)
    {
        double a = degrees * Math.PI / 180;
        return (cx + u * Math.Cos(a) - v * Math.Sin(a), cy + u * Math.Sin(a) + v * Math.Cos(a));
    }

    /// <summary>Número para mensagens (sem o ponto final do Fanuc).</summary>
    protected static string Fmt(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.GetCultureInfo("pt-BR"));

    private static string Unit(GeneratorParameter p) => p.Unit.Length == 0 ? "" : " " + p.Unit;
}
