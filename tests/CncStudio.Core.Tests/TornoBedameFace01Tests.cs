using System.Text.Json;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Scene;
using CncStudio.Core.Setup;

namespace CncStudio.Core.Tests;

/// <summary>TORNO-BEDAME-FACE-01: bedame de face como tipo próprio (banco, setup, cabeçalho e forma de corte).</summary>
public sealed class TornoBedameFace01Tests
{
    [Fact]
    public void Codigo_do_banco_e_tipo_do_setup()
    {
        Assert.Equal(BankToolType.PartFace, BankToolTypes.FromCode("bedame-face"));
        Assert.Equal("bedame-face", BankToolTypes.Code(BankToolType.PartFace));
        Assert.Equal(ToolKind.PartFace, BankToolTypes.ToToolKind(BankToolType.PartFace));
        Assert.Equal(BankToolType.PartFace, BankToolTypes.FromToolKind(ToolKind.PartFace));
        Assert.True(BankToolTypes.Accepts(ToolBankMachine.Lathe, BankToolType.PartFace));
        Assert.False(BankToolTypes.Accepts(ToolBankMachine.Mill, BankToolType.PartFace));
        Assert.True(BankToolTypes.IsParting(BankToolType.PartFace));
        Assert.Equal("Bedame de face", ToolBankPick.TypeName(BankToolType.PartFace));
        Assert.True(new SetupTool { Kind = ToolKind.PartFace }.IsLathe);
    }

    [Fact]
    public void Tipos_antigos_mantem_o_codigo()
    {
        // banco antigo abre igual: os códigos de sempre não mudam
        Assert.Equal(BankToolType.PartExternal, BankToolTypes.FromCode("bedame-externo"));
        Assert.Equal(BankToolType.PartInternal, BankToolTypes.FromCode("bedame-interno"));
        Assert.Equal("\"bedame\"", JsonSerializer.Serialize(ToolKind.PartExternal));
        Assert.Equal("\"bedame-face\"", JsonSerializer.Serialize(ToolKind.PartFace));
    }

    [Fact]
    public void Linha_FERRAMENTA_escrita_e_lida()
    {
        var tool = new LatheTool(8, "Bedame de face 3") { Type = BankToolType.PartFace, InsertWidth = 3 };
        string note = CamHandoffProgram.LatheToolNote(tool)!;
        Assert.StartsWith("FERRAMENTA T8 BEDAME-FACE L3", note, StringComparison.Ordinal);

        string program = "%\nO1 (X)\n(" + CamHandoffProgram.Signature + ")\n(" + note + ")\nT0808\nG0 X27. Z2.\nM30\n%";
        SetupTool read = ProgramSetupHeader.Detect(program, [(8, 4)])[0].Tool!;
        Assert.Equal(ToolKind.PartFace, read.Kind);
        Assert.Equal(3, read.InsertWidth);
        Assert.Equal("(FERRAMENTA T8 BEDAME-FACE L3)", "(" + ProgramSetupHeader.ToolNote(read, MachineKind.Lathe) + ")");
    }

    [Fact]
    public void Corte_tem_a_largura_no_raio_e_so_a_aresta_em_Z()
    {
        LatheToolShape.CutSpec cut = LatheToolShape.CutOf(new SetupTool { Kind = ToolKind.PartFace, InsertWidth = 3 });
        Assert.Equal(3, cut.RadialWidth);
        Assert.Equal(0, cut.Offset);
        Assert.True(cut.HalfWidth < 0.1);

        // o bedame radial continua com a largura em Z e sem largura no raio
        LatheToolShape.CutSpec radial = LatheToolShape.CutOf(new SetupTool { Kind = ToolKind.PartExternal, InsertWidth = 3 });
        Assert.Equal(1.5, radial.HalfWidth);
        Assert.Equal(0, radial.RadialWidth);
    }

    [Fact]
    public void Desenho_tem_a_lamina_para_dentro_do_X_e_ao_longo_de_Z()
    {
        LatheToolShape shape = LatheToolShape.Of(new SetupTool { Kind = ToolKind.PartFace, InsertWidth = 3 });
        Assert.Equal(-3, shape.Insert.Min(p => p.X), 6);
        Assert.Equal(0, shape.Insert.Max(p => p.X), 6);
        Assert.Equal(0, shape.Insert.Min(p => p.Z), 6);
        Assert.True(shape.Insert.Max(p => p.Z) > 10);
        Assert.False(LatheToolShape.IsInternal(ToolKind.PartFace));
    }
}

/// <summary>TORNO-BEDAME-FACE-01 S3: o canal de face avisa (Conferir) quando a ferramenta não é bedame de face.</summary>
public sealed class TornoBedameFace01CamTests
{
    private static LatheOperationSpec Face(BankToolType? type) =>
        new(LatheOpKind.FaceGrooving, new LatheTool(8, "Bedame") { Type = type });

    [Fact]
    public void Bedame_radial_no_canal_de_face_avisa()
    {
        string note = ToolBankPick.FaceGrooveToolNote(Face(BankToolType.PartExternal))!;
        Assert.Contains("T8 (Bedame externo)", note, StringComparison.Ordinal);
        Assert.Contains("\"Bedame de face\"", note, StringComparison.Ordinal);
    }

    [Fact]
    public void Bedame_de_face_ou_tipo_nao_informado_nao_avisa()
    {
        Assert.Null(ToolBankPick.FaceGrooveToolNote(Face(BankToolType.PartFace)));
        Assert.Null(ToolBankPick.FaceGrooveToolNote(Face(null)));
        Assert.Null(ToolBankPick.FaceGrooveToolNote(new LatheOperationSpec(LatheOpKind.Grooving, new LatheTool(3) { Type = BankToolType.PartExternal })));
    }
}
