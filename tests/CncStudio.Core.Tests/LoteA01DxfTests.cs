using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>Lote A (A8): DXF com entidade espelhada (normal para baixo, 210/220/230 = 0, 0, −1) entra no lugar certo.</summary>
public class LoteA01DxfTests
{
    private const string Mirrored = "210\n0\n220\n0\n230\n-1\n";

    private static string Dxf(params string[] entities) => "0\nSECTION\n2\nENTITIES\n" + string.Concat(entities) + "0\nENDSEC\n0\nEOF\n";

    private static string Line(double x1, double y1, double x2, double y2) =>
        FormattableString.Invariant($"0\nLINE\n10\n{x1}\n20\n{y1}\n11\n{x2}\n21\n{y2}\n");

    /// <summary>Ponto do arco mais longe em +X.</summary>
    private static double MaxX(Contour c) => c.Sample(1e-5).Max(p => p.X);

    [Fact]
    public void Circulo_espelhado_fica_em_X30()
    {
        DxfImportResult r = DxfImporter.Parse(Dxf("0\nCIRCLE\n10\n-30\n20\n20\n30\n0\n40\n5\n" + Mirrored));
        Contour c = Assert.Single(r.Contours);
        Assert.Equal(30, c.Segments[0].Center.X, 9);
        Assert.Equal(20, c.Segments[0].Center.Y, 9);
        Assert.Equal(Math.PI * 25, c.SignedArea, 6);
        Assert.DoesNotContain(r.Warnings, w => w.Contains("plano", StringComparison.Ordinal));
    }

    [Fact]
    public void Arco_espelhado_fecha_com_a_linha()
    {
        // meia-lua à direita de X10: a linha vem sempre nas coordenadas do desenho; só o arco vem no plano da entidade
        string arc = "0\nARC\n10\n-10\n20\n0\n40\n5\n50\n90\n51\n270\n" + Mirrored;
        DxfImportResult r = DxfImporter.Parse(Dxf(Line(10, 5, 10, -5), arc));
        Assert.Empty(r.OpenChains);
        Contour c = Assert.Single(r.Contours);
        Assert.Equal(10, Assert.Single(c.Segments, s => s.IsArc).Center.X, 9);
        Assert.Equal(Math.PI * 25 / 2, Math.Abs(c.SignedArea), 6);
        Assert.Equal(15, MaxX(c), 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Polilinha_espelhada_leva_o_arco_junto(bool old)
    {
        // quadrado de X10 a X20 com meia volta para fora no lado X20 (vai até X25)
        (double X, double Y, double Bulge)[] v = [(-10, 0, 0), (-20, 0, -1), (-20, 10, 0), (-10, 10, 0)];
        string body = string.Concat(v.Select(p => (old ? "0\nVERTEX\n8\n0\n" : "") + FormattableString.Invariant($"10\n{p.X}\n20\n{p.Y}\n42\n{p.Bulge}\n")));
        string text = old
            ? "0\nPOLYLINE\n66\n1\n10\n0\n20\n0\n70\n1\n" + Mirrored + body + "0\nSEQEND\n"
            : "0\nLWPOLYLINE\n90\n4\n70\n1\n" + body + Mirrored;
        Contour c = Assert.Single(DxfImporter.Parse(Dxf(text)).Contours);
        Assert.True(c.IsClosed);
        Assert.Equal(100 + (Math.PI * 25 / 2), Math.Abs(c.SignedArea), 6);
        Assert.Equal(25, MaxX(c), 3);
    }

    [Fact]
    public void Plano_inclinado_nao_entra_e_avisa()
    {
        DxfImportResult r = DxfImporter.Parse(Dxf("0\nCIRCLE\n10\n5\n20\n5\n40\n2\n210\n0\n220\n-1\n230\n0\n", "0\nCIRCLE\n10\n5\n20\n5\n40\n10\n"));
        Assert.Equal(Math.PI * 100, Assert.Single(r.Contours).SignedArea, 6);
        Assert.Contains(r.Warnings, w => w.StartsWith("1 × CIRCLE fora do plano XY", StringComparison.Ordinal));
    }

    [Fact]
    public void Polilinha_3D_ja_vem_nas_coordenadas_do_desenho()
    {
        string v = "0\nVERTEX\n10\n10\n20\n0\n0\nVERTEX\n10\n20\n20\n0\n0\nVERTEX\n10\n20\n20\n10\n0\nSEQEND\n";
        Contour c = Assert.Single(DxfImporter.Parse(Dxf("0\nPOLYLINE\n70\n9\n" + Mirrored + v)).Contours);
        Assert.All(c.Segments, s => Assert.True(s.Start.X > 9));
    }
}
