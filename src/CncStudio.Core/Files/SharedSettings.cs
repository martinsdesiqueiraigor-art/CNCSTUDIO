using System.Text.Json.Nodes;

namespace CncStudio.Core.Files;

/// <summary>
/// FUNDO-BANCO-01: a configuração é um arquivo só, e pode haver duas janelas do programa abertas. Cada uma grava apenas o que ela mudou
/// desde a última vez que leu ou gravou; no resto vale o que está no disco. Antes, a última a gravar devolvia tudo ao que ela leu ao abrir.
/// </summary>
public static class SharedSettings
{
    /// <summary>
    /// Junta o que esta janela tem com o que está no disco, campo a campo. Os três lados vêm da mesma serialização. Mudança dos dois lados
    /// no mesmo campo: vale a desta janela, a última a gravar.
    /// </summary>
    /// <param name="known">O que esta janela leu ou gravou por último.</param>
    /// <param name="mine">O que ela tem agora.</param>
    /// <param name="disk">O que está no arquivo.</param>
    /// <param name="listKeys">Listas juntadas item a item: nome do campo → campo que identifica o item. O item vai sempre inteiro.</param>
    /// <param name="maps">Campos com nome → valor, juntados por nome.</param>
    public static JsonObject Merge(JsonObject known, JsonObject mine, JsonObject disk, IReadOnlyDictionary<string, string> listKeys, IReadOnlySet<string> maps)
    {
        var result = new JsonObject();
        foreach ((string name, JsonNode? value) in mine)
        {
            JsonNode? before = known[name], there = disk[name];
            JsonNode? kept = value;
            if (disk.ContainsKey(name))
            {
                if (JsonNode.DeepEquals(value, before))
                {
                    kept = there;
                }
                else if (listKeys.TryGetValue(name, out string? key) && Items(value, key) is { } m && Items(before, key) is { } k && Items(there, key) is { } d)
                {
                    kept = new JsonArray([.. Join(k, m, d).Select(i => i.Value?.DeepClone())]);
                }
                else if (maps.Contains(name) && value is JsonObject mo && there is JsonObject o)
                {
                    kept = new JsonObject(Join([.. before as JsonObject ?? []], [.. mo], [.. o]).Select(i => KeyValuePair.Create(i.Key, i.Value?.DeepClone())));
                }
            }

            result[name] = kept?.DeepClone();
        }

        return result;
    }

    // A ordem desta janela primeiro; depois o que só a outra tem
    private static List<KeyValuePair<string, JsonNode?>> Join(List<KeyValuePair<string, JsonNode?>> known, List<KeyValuePair<string, JsonNode?>> mine, List<KeyValuePair<string, JsonNode?>> disk)
    {
        var before = new Dictionary<string, JsonNode?>(known);
        var here = new Dictionary<string, JsonNode?>(mine);
        var there = new Dictionary<string, JsonNode?>(disk);
        var list = new List<KeyValuePair<string, JsonNode?>>();
        foreach ((string key, JsonNode? value) in mine)
        {
            bool unchanged = before.TryGetValue(key, out JsonNode? old) && JsonNode.DeepEquals(old, value);
            if (!unchanged)
            {
                list.Add(new(key, value));
            }
            else if (there.TryGetValue(key, out JsonNode? now)) // sem mudar aqui: vale o disco, inclusive se a outra janela apagou
            {
                list.Add(new(key, now));
            }
        }

        // só no disco: entra se é novo ou se a outra janela mexeu; apagado aqui e sem mudança lá, fica apagado
        list.AddRange(disk.Where(i => !here.ContainsKey(i.Key) && !(before.TryGetValue(i.Key, out JsonNode? old) && JsonNode.DeepEquals(old, i.Value))));
        return list;
    }

    // Null = não dá para juntar por item (não é lista, item sem identificação ou repetido)
    private static List<KeyValuePair<string, JsonNode?>>? Items(JsonNode? node, string key)
    {
        if (node is not JsonArray array)
        {
            return null;
        }

        var items = new List<KeyValuePair<string, JsonNode?>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? item in array)
        {
            if (item is not JsonObject o || o[key]?.ToString() is not { } id || !seen.Add(id))
            {
                return null;
            }

            items.Add(new(id, item));
        }

        return items;
    }

    /// <summary>
    /// Roda ler, juntar e gravar com o arquivo reservado, para duas janelas que gravam ao mesmo tempo (as duas fechando) não se atropelarem.
    /// Sem conseguir a reserva em <paramref name="waitMs"/>, segue sem ela: melhor gravar do que perder a mudança.
    /// </summary>
    public static void Exclusive(string path, Action action, int waitMs = 2000)
    {
        FileStream? hold = null;
        long until = Environment.TickCount64 + waitMs;
        while (hold is null)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                hold = new FileStream(path + ".trava", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                if (Environment.TickCount64 >= until || !Directory.Exists(Path.GetDirectoryName(path)))
                {
                    break;
                }

                Thread.Sleep(15);
            }
        }

        using (hold)
        {
            action();
        }
    }
}
