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

/// <summary>TORNO-BEDAME-FACE-01 S2: a barra do torno guarda o canal de face como vão anelar.</summary>
public sealed class TornoBedameFace01StockTests
{
    // barra Ø50 com furo Ø18, de Z−40 a Z0; canal de face Ø21 a Ø27 (bedame 3 com a aresta de fora em Ø27)
    private static CncStudio.Core.Simulation.TurningStock Bar() => new(-40, 0, 25, 9);

    private static int SliceAt(CncStudio.Core.Simulation.TurningStock s, double z) => (int)Math.Floor((z - s.MinZ) / s.SliceLength);

    private static void Plunge(CncStudio.Core.Simulation.TurningStock s, double fromZ, double toZ)
    {
        for (double z = fromZ; z >= toZ - 1e-9; z -= s.SliceLength / 2)
        {
            s.CutRing(z, 13.5, 3, LatheToolShape.FaceBladeEdge, 8);
        }
    }

    [Fact]
    public void Canal_de_face_abre_o_anel_e_deixa_o_furo_e_o_externo()
    {
        var s = Bar();
        Plunge(s, 2, -3);
        int i = SliceAt(s, -1.5);
        Assert.True(s.HasGap(i));
        Assert.Equal(10.5f, s.GapInner[i], 3);
        Assert.Equal(13.5f, s.GapOuter[i], 3);
        Assert.Equal(25f, s.Outer[i]);
        Assert.Equal(9f, s.Inner[i]);
        Assert.Equal(8, s.GapTool[i]);
        Assert.False(s.HasGap(SliceAt(s, -4)));
    }

    [Fact]
    public void Rapido_no_canal_aberto_nao_tira_material_e_na_face_tira()
    {
        var s = Bar();
        Assert.False(s.CutRing(2, 13.5, 3, LatheToolShape.FaceBladeEdge)); // na frente da face: nada
        Plunge(s, 0, -3);
        Assert.False(s.CutRing(-0.5, 13.5, 3, LatheToolShape.FaceBladeEdge)); // recuo dentro do canal
        Assert.True(s.CutRing(-1, 17, 3, LatheToolShape.FaceBladeEdge)); // outro Ø, ainda material
    }

    [Fact]
    public void Corte_radial_com_canal_corta_pela_borda_mais_perto_e_junta_quando_encosta()
    {
        var s = Bar();
        Plunge(s, 0, -3);
        int i = SliceAt(s, -1.5);
        Assert.False(s.Cut(-1.5, 12, 0.4, 0, 1)); // ponta dentro do vão: nada
        Assert.True(s.Cut(-1.5, 10, 0.4, 0, 2)); // entre o furo (9) e o vão (10,5), mais perto do vão: alarga o vão
        Assert.Equal(10f, s.GapInner[i], 3);
        Assert.True(s.Cut(-1.5, 20, 0.4, 0, 3)); // perto do externo: baixa o externo
        Assert.Equal(20f, s.Outer[i], 3);
        Assert.True(s.HasGap(i));

        // um anel que encosta no externo e chega no vão junta tudo: o externo cai até o começo do vão
        Assert.True(s.CutRing(-1.5, 20, 7, LatheToolShape.FaceBladeEdge, 4));
        Assert.False(s.HasGap(i));
        Assert.Equal(10f, s.Outer[i], 3);
        Assert.Equal(9f, s.Inner[i], 3);
    }

    [Fact]
    public void Copia_e_volta_guardam_o_vao()
    {
        var s = Bar();
        Plunge(s, 0, -3);
        var copy = s.TakeSnapshot();
        s.Reset();
        Assert.False(s.HasGap(SliceAt(s, -1.5)));
        s.Restore(copy);
        Assert.True(s.HasGap(SliceAt(s, -1.5)));
    }

    [Fact]
    public void Malha_tem_as_paredes_do_canal()
    {
        var plain = Bar();
        var grooved = Bar();
        Plunge(grooved, 0, -3);
        int Count(CncStudio.Core.Simulation.TurningStock st)
        {
            int n = 0;
            CncStudio.Core.Rendering.LatheSolidRenderer.EmitQuads(st, false, (a, b, c, d, nn, surf) => n++);
            return n;
        }

        Assert.True(Count(grooved) > Count(plain));
    }
}
