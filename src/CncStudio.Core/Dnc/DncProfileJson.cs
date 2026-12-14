using System.Text.Json;
using System.Text.Json.Serialization;

namespace CncStudio.Core.Dnc;

/// <summary>Lista de perfis guardada no navegador (localStorage cc.dnc.perfis).</summary>
public sealed class DncProfileList
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public List<DncProfile> Profiles { get; set; } = [];
}

/// <summary>Leitura e gravação dos perfis em JSON (com geração de código: funciona no navegador). Nunca lança exceção.</summary>
public static class DncProfileJson
{
    public static string Serialize(DncProfileList list) =>
        JsonSerializer.Serialize(list, DncJsonContext.Default.DncProfileList);

    /// <summary>Lê a lista. Texto vazio, inválido ou de versão mais nova = lista vazia e aviso (exceto vazio).</summary>
    public static (DncProfileList List, string? Warning) Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (new DncProfileList(), null);
        try
        {
            DncProfileList? list = JsonSerializer.Deserialize(json, DncJsonContext.Default.DncProfileList);
            if (list is null) return (new DncProfileList(), "Os perfis salvos estão corrompidos.");
            if (list.Version > DncProfileList.CurrentVersion)
                return (new DncProfileList(), "Os perfis salvos são de uma versão mais nova do Casillas Code.");
            list.Profiles ??= [];
            list.Profiles.RemoveAll(p => p is null);
            return (list, null);
        }
        catch (JsonException)
        {
            return (new DncProfileList(), "Os perfis salvos estão corrompidos.");
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = false, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(DncProfileList))]
internal partial class DncJsonContext : JsonSerializerContext;
