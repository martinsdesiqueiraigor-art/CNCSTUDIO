using System.Text.Json.Nodes;

namespace CncStudio.Core.Cam;

/// <summary>
/// TORNO-FERR-01: chaves opcionais da cópia da ferramenta de torno dentro do objeto "tool" do <c>.casillas-job</c> do torno. Sem
/// versão nova: valor ausente não grava e volta ausente; trabalho antigo abre e grava igual.
/// </summary>
internal static class LatheToolJson
{
    public static void Write(JsonObject o, LatheTool t)
    {
        Put(o, "type", t.Type is { } type ? BankToolTypes.Code(type) : null);
        Put(o, "isoCode", t.IsoCode);
        Put(o, "noseRadius", t.NoseRadius);
        Put(o, "insertWidth", t.InsertWidth);
        Put(o, "diameter", t.Diameter);
        Put(o, "tipAngle", t.TipAngle);
        Put(o, "hand", t.Hand is { } hand ? LatheToolCodes.Code(hand) : null);
        Put(o, "reference", t.Reference is { } r ? LatheToolCodes.Code(r) : null);
        Put(o, "holderCode", t.HolderCode);
        Put(o, "leadAngle", t.LeadAngle);
        if (t.Offset is { } offset)
        {
            o["offset"] = offset;
        }

        Put(o, "cuttingLength", t.CuttingLength);
        if (t.F is { } f)
        {
            o["f"] = f;
        }
    }

    public static LatheTool Read(JsonObject o, LatheTool t)
    {
        BankToolType? type = Str(o, "type") is { } code
            ? BankToolTypes.FromCode(code) ?? throw new CamJobJson.FormatException($"Tipo de ferramenta desconhecido: \"{code}\".")
            : null;
        LatheToolHand? hand = Str(o, "hand") is { } h
            ? LatheToolCodes.HandFrom(h) ?? throw new CamJobJson.FormatException($"Lado da ferramenta desconhecido: \"{h}\".")
            : null;
        LatheToolReference? reference = Str(o, "reference") is { } rf
            ? LatheToolCodes.ReferenceFrom(rf) ?? throw new CamJobJson.FormatException($"Referência da ferramenta desconhecida: \"{rf}\".")
            : null;
        double? offset = Num(o, "offset");
        if (offset is { } of && (of != Math.Floor(of) || of is < 1 or > 99))
        {
            throw new CamJobJson.FormatException("O corretor da ferramenta vai de 1 a 99.");
        }

        return t with
        {
            F = Num(o, "f") is { } armario ? (int)armario : null,
            CuttingLength = Num(o, "cuttingLength"),
            Type = type,
            IsoCode = Str(o, "isoCode"),
            NoseRadius = Num(o, "noseRadius"),
            InsertWidth = Num(o, "insertWidth"),
            Diameter = Num(o, "diameter"),
            TipAngle = Num(o, "tipAngle"),
            Hand = hand,
            Reference = reference,
            HolderCode = Str(o, "holderCode"),
            LeadAngle = Num(o, "leadAngle"),
            Offset = offset is { } v ? (int)v : null,
        };
    }

    private static void Put(JsonObject o, string key, double? value)
    {
        if (value is { } v)
        {
            o[key] = v;
        }
    }

    private static void Put(JsonObject o, string key, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            o[key] = value;
        }
    }

    private static double? Num(JsonObject o, string key) => o[key] is null ? null : CamJobJson.Num(o, key);

    private static string? Str(JsonObject o, string key) => o[key] is null ? null : CamJobJson.Str(o, key);
}
