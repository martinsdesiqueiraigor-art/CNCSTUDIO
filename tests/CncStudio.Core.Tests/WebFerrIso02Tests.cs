using CncStudio.Core.Scene;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>WEB-FERR-ISO-02: código curto gravado pelas listas do cadastro (forma + tamanho; ângulo do suporte).</summary>
public class WebFerrIso02Tests
{
    [Theory]
    [InlineData("D11", 'D', 55, 11, 3.97)]
    [InlineData("v16", 'V', 35, 16, 4.76)]
    [InlineData("C12", 'C', 80, 12, 4.76)]
    [InlineData("R16", 'R', 0, 16, 6.35)]
    [InlineData("C25", 'C', 80, 25, 4.76)]
    public void CodigoCurtoDaListaDaFormaETamanho(string code, char shape, double angle, double size, double thickness)
    {
        InsertIso? iso = InsertIso.Parse(code);
        Assert.NotNull(iso);
        Assert.Equal(shape, iso.Shape);
        Assert.Equal(angle, iso.NoseAngle);
        Assert.Equal(size, iso.Size);
        Assert.Equal(thickness, iso.Thickness, 2);
        Assert.Null(iso.NoseRadius);
    }

    [Theory]
    [InlineData("D1")]
    [InlineData("D110")]
    [InlineData("X11")]
    [InlineData("D00")]
    public void CodigoCurtoInvalidoNaoELido(string code) => Assert.Null(InsertIso.Parse(code));

    [Theory]
    [InlineData("93", 93)]
    [InlineData("107.5", 107.5)]
    [InlineData("107,5", 107.5)]
    [InlineData("45°", 45)]
    public void AnguloDoSuporteDaLista(string holder, double kappa) => Assert.Equal(kappa, InsertIso.HolderApproach(holder));

    [Theory]
    [InlineData("10")]
    [InlineData("150")]
    [InlineData("9")]
    public void AnguloForaDaFaixaNaoVale(string holder) => Assert.Null(InsertIso.HolderApproach(holder));

    [Fact]
    public void ListaDesenhaIgualAoCodigoCompleto()
    {
        LatheToolShape full = LatheToolShape.Of(new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = "DCMT11T308", HolderCode = "SDJCR2525M11" });
        LatheToolShape list = LatheToolShape.Of(new SetupTool { Kind = ToolKind.TurnExternal, IsoCode = "D11", HolderCode = "93" });
        Assert.Equal(full.Insert.Count, list.Insert.Count);
        for (int i = 0; i < full.Insert.Count; i++)
        {
            Assert.Equal(full.Insert[i].Item1, list.Insert[i].Item1, 6);
            Assert.Equal(full.Insert[i].Item2, list.Insert[i].Item2, 6);
        }

        Assert.Equal(full.Thickness, list.Thickness, 6);
    }
}
