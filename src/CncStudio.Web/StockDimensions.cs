using System.Globalization;
using System.Text.Json;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Setup;
using CncStudio.Core.Simulation;

namespace CncStudio.Web;

/// <summary>
/// WEB-FERR-DESENHO-01 S2: cotas do bruto no 3D. Só saem quando o bruto é conhecido (setup ou comentário BRUTO do
/// programa); bruto calculado pela trajetória não tem cota (nada suposto). Fresa: X × Y × Z do bloco; torno: Ø e comprimento
/// da barra redonda. Bruto redondo na fresa, sextavado ou com eixo rotativo ficam sem cota (o 3D usa outra forma).
/// </summary>
internal static class StockDimensions
{
    private static string N(double v) => v.ToString("0.###", BrazilianCulture.Instance);

    // JSON escrito à mão: o build da web corta a reflexão do System.Text.Json (JsonArray com double falha no navegador)
    private static string P(double x, double y, double z) => string.Create(CultureInfo.InvariantCulture, $"[{Math.Round(x, 4)},{Math.Round(y, 4)},{Math.Round(z, 4)}]");

    private static string Dim(string a, string b, string offset, string text) =>
        "{\"a\":" + a + ",\"b\":" + b + ",\"o\":" + offset + ",\"text\":" + JsonEncodedText.Encode(text).ToString().Insert(0, "\"") + "\"}";

    /// <summary>JSON da lista de cotas (vazio quando não há cota a mostrar).</summary>
    public static string For(MachiningSetup setup, MachineKind machine, string programText, Bounds3 cutting, bool rotary)
    {
        if (rotary)
        {
            return "";
        }

        EffectiveStockResult result = SetupBinding.EffectiveStock(setup, machine, programText, cutting);
        if (result.Source == StockSource.Automatic || result.Stock is not { IsValid: true } stock)
        {
            return "";
        }

        SetupStockKind? kind = result.Source == StockSource.Setup ? setup.Stock?.Kind : null;
        var list = new List<string>();
        if (stock.Machine == MachineKind.Lathe)
        {
            if (kind is SetupStockKind.Prism or SetupStockKind.Hexagon || stock.Section is not null)
            {
                return "";
            }

            // Barra deitada: no 3D o Z do torno vira o X da cena e o raio vira a altura (SceneMeshes.LatheToWorld)
            double r = stock.MaxX, gap = Math.Max(4, Math.Max(stock.Length, stock.Diameter) * 0.12);
            list.Add(Dim(P(stock.MaxZ, 0, -r), P(stock.MaxZ, 0, r), P(gap, 0, 0), "Ø" + N(stock.Diameter)));
            list.Add(Dim(P(stock.MinZ, 0, -r), P(stock.MaxZ, 0, -r), P(0, 0, -gap), "Comprimento " + N(stock.Length)));
        }
        else
        {
            if (kind is not null and not SetupStockKind.Prism)
            {
                return "";
            }

            double dx = stock.MaxX - stock.MinX, dy = stock.MaxY - stock.MinY, dz = stock.MaxZ - stock.MinZ;
            double gap = Math.Max(4, Math.Max(dx, Math.Max(dy, dz)) * 0.1);
            list.Add(Dim(P(stock.MinX, stock.MinY, stock.MinZ), P(stock.MaxX, stock.MinY, stock.MinZ), P(0, -gap, 0), "X " + N(dx)));
            list.Add(Dim(P(stock.MaxX, stock.MinY, stock.MinZ), P(stock.MaxX, stock.MaxY, stock.MinZ), P(gap, 0, 0), "Y " + N(dy)));
            list.Add(Dim(P(stock.MinX, stock.MinY, stock.MinZ), P(stock.MinX, stock.MinY, stock.MaxZ), P(-gap, 0, 0), "Z " + N(dz)));
        }

        return "[" + string.Join(",", list) + "]";
    }
}
