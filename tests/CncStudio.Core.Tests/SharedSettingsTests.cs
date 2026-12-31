using System.Text.Json.Nodes;
using CncStudio.Core.Files;

namespace CncStudio.Core.Tests;

/// <summary>FUNDO-BANCO-01: duas janelas abertas gravam a mesma configuração sem uma desfazer a outra.</summary>
public class SharedSettingsTests
{
    private static readonly Dictionary<string, string> Lists = new() { ["L"] = "Id" };
    private static readonly HashSet<string> Maps = ["M"];

    private static string Merge(string known, string mine, string disk) =>
        SharedSettings.Merge(JsonNode.Parse(known)!.AsObject(), JsonNode.Parse(mine)!.AsObject(), JsonNode.Parse(disk)!.AsObject(), Lists, Maps).ToJsonString();

    [Theory]
    // campo: só o outro mudou; só este mudou; os dois (vale quem grava); voltar para vazio também é mudança
    [InlineData("""{"A":1}""", """{"A":1}""", """{"A":2}""", """{"A":2}""")]
    [InlineData("""{"A":1}""", """{"A":3}""", """{"A":1}""", """{"A":3}""")]
    [InlineData("""{"A":1}""", """{"A":3}""", """{"A":2}""", """{"A":3}""")]
    [InlineData("""{"A":1}""", """{"A":null}""", """{"A":1}""", """{"A":null}""")]
    // lista por item: cada lado mexeu num item e pôs um novo
    [InlineData("""{"L":[{"Id":1,"X":0},{"Id":2,"X":0}]}""", """{"L":[{"Id":1,"X":5},{"Id":2,"X":0},{"Id":3,"X":0}]}""", """{"L":[{"Id":1,"X":0},{"Id":2,"X":7},{"Id":4,"X":0}]}""",
        """{"L":[{"Id":1,"X":5},{"Id":2,"X":7},{"Id":3,"X":0},{"Id":4,"X":0}]}""")]
    // apagado aqui sai; apagado lá também sai
    [InlineData("""{"L":[{"Id":1},{"Id":2},{"Id":3}]}""", """{"L":[{"Id":2},{"Id":3}]}""", """{"L":[{"Id":1},{"Id":2}]}""", """{"L":[{"Id":2}]}""")]
    // item repetido: não dá para juntar, vale a lista desta janela
    [InlineData("""{"L":[]}""", """{"L":[{"Id":1},{"Id":1}]}""", """{"L":[{"Id":2}]}""", """{"L":[{"Id":1},{"Id":1}]}""")]
    [InlineData("""{"M":null}""", """{"M":{"G71":{"D":"1"}}}""", """{"M":{"G76":{"D":"2"}}}""", """{"M":{"G71":{"D":"1"},"G76":{"D":"2"}}}""")]
    public void Junta(string known, string mine, string disk, string expected) => Assert.Equal(expected, Merge(known, mine, disk));

    [Fact]
    public void Duas_gravacoes_ao_mesmo_tempo_nao_se_perdem()
    {
        string folder = Directory.CreateTempSubdirectory("casillas-trava-").FullName;
        string path = Path.Combine(folder, "conta.txt");
        File.WriteAllText(path, "0");
        Thread[] threads = [.. Enumerable.Range(0, 4).Select(_ => new Thread(() =>
        {
            for (int i = 0; i < 25; i++)
            {
                SharedSettings.Exclusive(path, () => File.WriteAllText(path, (int.Parse(File.ReadAllText(path)) + 1).ToString()), waitMs: 60_000);
            }
        }))];
        Array.ForEach(threads, t => t.Start());
        Array.ForEach(threads, t => t.Join());
        Assert.Equal("100", File.ReadAllText(path));
        Directory.Delete(folder, true);
    }
}
