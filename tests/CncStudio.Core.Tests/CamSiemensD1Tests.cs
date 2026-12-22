using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CAM-SIEMENS-D1: na fresa Siemens o D é sempre 1 (a aresta da ferramenta).</summary>
public class CamSiemensD1Tests
{
    [Fact]
    public void T4_sai_com_D1_no_Siemens_e_o_Fanuc_continua_com_o_numero_da_ferramenta()
    {
        var tool = new CamTool(4, 10, 3000, 500, 200, "Fresa D10");
        CamOperation op = CamOperations.Facing(tool, new CamLevels(50, 2, 0, -3, 3), 0, 0, 60, 40, 70).Operation!;
        string siemens = CamPost.Generate([op], new PostOptions(CamDialect.Siemens));
        Assert.Contains("T4\nM6\nD1 ; Fresa D10", siemens.Replace("\r\n", "\n"));
        Assert.DoesNotContain("D4", siemens);
        string fanuc = CamPost.Generate([op], new PostOptions(CamDialect.Fanuc));
        Assert.Contains("T4 M6", fanuc);
        Assert.Contains("H4", fanuc);
    }
}
