using System.Security.Cryptography;
using System.Text;
using CncStudio.Core.Dialects;
using CncStudio.Core.Generators;
using CncStudio.Core.Parsing;
using CncStudio.Core.Trajectory;
using Xunit;

namespace CncStudio.Core.Tests;

/// <summary>MACRO-SIEMENS-01: geradores em Siemens (programa pronto e parâmetros R), com o Fanuc igual ao de antes.</summary>
public class SiemensGeneratorTests
{
    /// <summary>Quatro conjuntos de valores por gerador: padrão, topo do bruto em Z3, ângulo/picada/esquerda, e ferramenta 12 com larguras diferentes.</summary>
    private static Dictionary<string, double> Case(ProgramGenerator g, int number)
    {
        var v = g.Defaults.ToDictionary(p => p.Key, p => p.Value);
        v["X"] = number == 0 ? 0 : 12.345;
        void Set(string id, string field, double value)
        {
            if (g.Id == id)
            {
                v[field] = value;
            }
        }

        switch (number)
        {
            case 1:
                v["W"] = 3;
                break;
            case 2:
                if (v.ContainsKey("A"))
                {
                    v["A"] = 30;
                }

                Set("bhc", "Q", 0);
                Set("grid", "Q", 2.5);
                Set("threadmill", "H", 1);
                Set("threadmill", "E", 1);
                Set("text", "K", 50);
                Set("text", "Q", 0.1);
                break;
            case 3:
                v["T"] = 12;
                v["F"] = 77.5;
                Set("threadmill", "H", 1);
                Set("slot", "J", 14);
                Set("facing", "J", 40);
                break;
        }

        return v;
    }

    private static string Program(ProgramGenerator g, IReadOnlyDictionary<string, double> v, GeneratorOutput output, GeneratorControl control)
    {
        GeneratorResult r = g.Generate(v, output, control);
        Assert.True(r.Ok, string.Join("; ", r.Errors));
        return r.Program;
    }

    private static List<Move> Run(string program, Dialect dialect)
    {
        ProgramAnalysis a = ProgramAnalyzer.Analyze(program, dialect);
        if (dialect == Dialect.Siemens)
        {
            Assert.DoesNotContain(a.Diagnostics, d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning);
        }

        return [.. a.ToolPath.Moves];
    }

    private static void SameMoves(IReadOnlyList<Move> expected, IReadOnlyList<Move> actual)
    {
        Assert.NotEmpty(expected);
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Motion, actual[i].Motion);
            Assert.InRange(expected[i].End.DistanceTo(actual[i].End), 0, 0.01);
            Assert.InRange(Math.Abs(expected[i].Feed - actual[i].Feed), 0, 0.01);
        }
    }

    public static IEnumerable<object[]> Cases(bool parametric) =>
        from g in Generators.Generators.All
        where !parametric || g.SupportsMacro
        from n in Enumerable.Range(0, 4)
        select new object[] { g.Id, n };

    /// <summary>Resumo do texto gerado antes desta mudança: o Fanuc não pode mudar nem um caractere.</summary>
    public static IEnumerable<object[]> FanucBefore() =>
    [
        ["bhc", 0, GeneratorOutput.Plain, "201EE023076E3490"],
        ["bhc", 0, GeneratorOutput.MacroCall, "0F09146CDBA260E8"],
        ["bhc", 1, GeneratorOutput.Plain, "CD796B57C1712AE6"],
        ["bhc", 1, GeneratorOutput.MacroCall, "BE759A0FCDEB06C8"],
        ["bhc", 2, GeneratorOutput.Plain, "B0BC886FB776960B"],
        ["bhc", 2, GeneratorOutput.MacroCall, "C615B588C8924F6B"],
        ["bhc", 3, GeneratorOutput.Plain, "A488800CBB4BCE69"],
        ["bhc", 3, GeneratorOutput.MacroCall, "150102195144B75A"],
        ["grid", 0, GeneratorOutput.Plain, "1B0EB027F64B310F"],
        ["grid", 0, GeneratorOutput.MacroCall, "8B4A8755BE0D4F66"],
        ["grid", 1, GeneratorOutput.Plain, "AB0D663E0ECE7D7C"],
        ["grid", 1, GeneratorOutput.MacroCall, "511E7508BFFF2D3D"],
        ["grid", 2, GeneratorOutput.Plain, "BE02EE2761A852C6"],
        ["grid", 2, GeneratorOutput.MacroCall, "924F2BB00A4C8CCA"],
        ["grid", 3, GeneratorOutput.Plain, "17760BA39BD85383"],
        ["grid", 3, GeneratorOutput.MacroCall, "2FC6BA6958244EB6"],
        ["pocket", 0, GeneratorOutput.Plain, "CBAC190A554CE66F"],
        ["pocket", 0, GeneratorOutput.MacroCall, "6649D384F8121521"],
        ["pocket", 1, GeneratorOutput.Plain, "02C42E2DD9C7E97C"],
        ["pocket", 1, GeneratorOutput.MacroCall, "DFC3CD5C3A11AD76"],
        ["pocket", 2, GeneratorOutput.Plain, "6A1D6E23E2234F25"],
        ["pocket", 2, GeneratorOutput.MacroCall, "3ADA7B7A48F3A03C"],
        ["pocket", 3, GeneratorOutput.Plain, "E78625425E91FFA8"],
        ["pocket", 3, GeneratorOutput.MacroCall, "20EBE957690305C2"],
        ["circpocket", 0, GeneratorOutput.Plain, "A450FE182C9886E0"],
        ["circpocket", 0, GeneratorOutput.MacroCall, "78BBAA1E19E4BC85"],
        ["circpocket", 1, GeneratorOutput.Plain, "5EE8354EEC35C0BD"],
        ["circpocket", 1, GeneratorOutput.MacroCall, "C4B91D46ED516904"],
        ["circpocket", 2, GeneratorOutput.Plain, "58646B13C0669574"],
        ["circpocket", 2, GeneratorOutput.MacroCall, "EE5A3998AE15A545"],
        ["circpocket", 3, GeneratorOutput.Plain, "4BE549203DCCF463"],
        ["circpocket", 3, GeneratorOutput.MacroCall, "12E2A15371076A88"],
        ["slot", 0, GeneratorOutput.Plain, "85C0FED44585402F"],
        ["slot", 0, GeneratorOutput.MacroCall, "2F5A646943F935A2"],
        ["slot", 1, GeneratorOutput.Plain, "8325C4DAC2813E9B"],
        ["slot", 1, GeneratorOutput.MacroCall, "D2F5CA27B83F2415"],
        ["slot", 2, GeneratorOutput.Plain, "AD7220C2B014B15C"],
        ["slot", 2, GeneratorOutput.MacroCall, "4AD27A1E35D32564"],
        ["slot", 3, GeneratorOutput.Plain, "A250D430AF549624"],
        ["slot", 3, GeneratorOutput.MacroCall, "678B7EBF4B4E4D94"],
        ["facing", 0, GeneratorOutput.Plain, "A559C80444724B57"],
        ["facing", 0, GeneratorOutput.MacroCall, "8F663BE44A5DAA01"],
        ["facing", 1, GeneratorOutput.Plain, "B440F9D2CAE84C8A"],
        ["facing", 1, GeneratorOutput.MacroCall, "FCD804C0ABCD70D1"],
        ["facing", 2, GeneratorOutput.Plain, "EE0F35ABF3178BC3"],
        ["facing", 2, GeneratorOutput.MacroCall, "B41A2B194C4A30C8"],
        ["facing", 3, GeneratorOutput.Plain, "9143092376F108DD"],
        ["facing", 3, GeneratorOutput.MacroCall, "FCDCE552633CCBFD"],
        ["helixhole", 0, GeneratorOutput.Plain, "49C3C05736D3E380"],
        ["helixhole", 0, GeneratorOutput.MacroCall, "F4B57B99CFCA970D"],
        ["helixhole", 1, GeneratorOutput.Plain, "D6E448AA717A3832"],
        ["helixhole", 1, GeneratorOutput.MacroCall, "4A17570D4D91D6DC"],
        ["helixhole", 2, GeneratorOutput.Plain, "0AC5E6427F36DD2C"],
        ["helixhole", 2, GeneratorOutput.MacroCall, "BDF8FB9056FC4F63"],
        ["helixhole", 3, GeneratorOutput.Plain, "C59169C770F35274"],
        ["helixhole", 3, GeneratorOutput.MacroCall, "C14337A9158FFD20"],
        ["threadmill", 0, GeneratorOutput.Plain, "4953C76B1C2DF92C"],
        ["threadmill", 0, GeneratorOutput.MacroCall, "7EA9C787B363D7BF"],
        ["threadmill", 1, GeneratorOutput.Plain, "A8629ED277B840F5"],
        ["threadmill", 1, GeneratorOutput.MacroCall, "100E7C2E6EAF9C76"],
        ["threadmill", 2, GeneratorOutput.Plain, "104EFDF80E502DD2"],
        ["threadmill", 2, GeneratorOutput.MacroCall, "813180068C285D1D"],
        ["threadmill", 3, GeneratorOutput.Plain, "895159CBC6F7F42C"],
        ["threadmill", 3, GeneratorOutput.MacroCall, "B6F10A99ACE9C39B"],
        ["text", 0, GeneratorOutput.Plain, "318A6E7F9B816EF2"],
        ["text", 1, GeneratorOutput.Plain, "0FB5A11EA669667F"],
        ["text", 2, GeneratorOutput.Plain, "851E9A9FAB20B67D"],
        ["text", 3, GeneratorOutput.Plain, "870DAD2A004B330F"],
    ];

    [Theory]
    [MemberData(nameof(FanucBefore))]
    public void Fanuc_sai_identico_ao_de_antes(string id, int number, GeneratorOutput output, string hash)
    {
        ProgramGenerator g = Generators.Generators.ById(id)!;
        string program = Program(g, Case(g, number), output, GeneratorControl.Fanuc);
        Assert.Equal(hash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(program)))[..16]);
    }

    [Theory]
    [MemberData(nameof(Cases), false)]
    public void Siemens_pronto_faz_os_mesmos_movimentos_do_Fanuc(string id, int number)
    {
        ProgramGenerator g = Generators.Generators.ById(id)!;
        var v = Case(g, number);
        List<Move> fanuc = Run(Program(g, v, GeneratorOutput.Plain, GeneratorControl.Fanuc), Dialect.Fanuc);
        List<Move> siemens = Run(Program(g, v, GeneratorOutput.Plain, GeneratorControl.Siemens), Dialect.Siemens);
        if (id is "bhc" or "grid")
        {
            // o ciclo recua e pica de outro jeito: compara a ordem, a posição e o fundo dos furos
            Assert.Equal(Holes(fanuc, v["Z"]), Holes(siemens, v["Z"]));
            Assert.Equal(v["Z"], siemens.Min(m => m.End.Z), 6);
            Assert.DoesNotContain(siemens, m => m.IsRapid && m.End.Z < v["W"] - 1e-6 && m.End.DistanceTo(m.Start) > 1e-6 && m.End.Z < m.Start.Z && v["Q"] == 0);
            return;
        }

        SameMoves(fanuc, siemens);
    }

    [Theory]
    [InlineData(null, GeneratorControl.Fanuc, GeneratorOutput.Plain)]
    [InlineData("plain", GeneratorControl.Fanuc, GeneratorOutput.Plain)]
    [InlineData("macro", GeneratorControl.Fanuc, GeneratorOutput.MacroCall)]
    [InlineData("siemens-plain", GeneratorControl.Siemens, GeneratorOutput.Plain)]
    [InlineData("siemens-macro", GeneratorControl.Siemens, GeneratorOutput.MacroCall)]
    public void Modo_da_tela_escolhe_controle_e_saida(string? mode, GeneratorControl control, GeneratorOutput output) =>
        Assert.Equal((control, output), GeneratorsJson.ParseMode(mode));

    [Fact]
    public void Texto_so_tem_programa_pronto_mesmo_pedindo_parametros_R()
    {
        string json = GeneratorsJson.Generate("text", """{"X":0,"Y":0,"TX":"AB","H":10,"L":100,"E":20,"A":0,"N":0,"K":0,"M":0,"Z":-0.3,"Q":0.3,"R":60,"F":200,"S":8000,"T":1}""", "siemens-macro");
        Assert.Contains("; TEXTO: AB", json);
        Assert.DoesNotContain("R1=", json);
    }

    [Fact]
    public void Programa_Siemens_abre_como_Siemens_e_a_ajuda_nao_fala_de_Fanuc()
    {
        Assert.Equal(Dialect.Siemens, DialectDetector.Detect("X" + GeneratorsJson.Extension(GeneratorControl.Siemens), ""));
        Assert.Equal(Dialect.Fanuc, DialectDetector.Detect("X" + GeneratorsJson.Extension(GeneratorControl.Fanuc), ""));
        foreach (ProgramGenerator g in Generators.Generators.All)
        {
            foreach (string text in g.Parameters.Select(p => p.Hint).Append(g.Description))
            {
                string help = GeneratorsJson.HelpFor(GeneratorControl.Siemens, text);
                Assert.DoesNotMatch(@"G8[13]|corretor H|G65", help);
            }
        }
    }

    private static List<(double X, double Y)> Holes(IEnumerable<Move> moves, double bottom) =>
        [.. moves.Where(m => !m.IsRapid && Math.Abs(m.End.Z - bottom) < 1e-6).Select(m => (Math.Round(m.End.X, 2), Math.Round(m.End.Y, 2)))];

    [Theory]
    [MemberData(nameof(Cases), false)]
    public void Siemens_pronto_nao_tem_nada_de_Fanuc(string id, int number)
    {
        ProgramGenerator g = Generators.Generators.ById(id)!;
        string text = Program(g, Case(g, number), GeneratorOutput.Plain, GeneratorControl.Siemens);
        string[] lines = [.. text.Split('\n').Select(l => l.Split(';')[0].Trim())];
        Assert.DoesNotContain(lines, l => l.Contains('%') || l.Contains('#') || l.Contains("G43") || l.Contains("G65") || l.Contains("G81") || l.Contains("G83") || l.StartsWith('O') || l.StartsWith('('));
        Assert.DoesNotContain(lines, l => System.Text.RegularExpressions.Regex.IsMatch(l, @"\d\.(\s|$)"));
        Assert.Contains("D1", lines);
        Assert.Equal("M30", lines.Last(l => l.Length > 0));
        Assert.All(text, c => Assert.True(c < 128, "sem acento"));
    }

    [Fact]
    public void Furacao_Siemens_usa_CYCLE81_sem_picada_e_CYCLE83_com_picada()
    {
        ProgramGenerator g = Generators.Generators.ById("bhc")!;
        var v = Case(g, 0);
        string peck = Program(g, v, GeneratorOutput.Plain, GeneratorControl.Siemens);
        Assert.Contains("F90\nMCALL CYCLE83(2,0,2,-12,,,3,0,,,1,1)\nX20 Y0\n", peck);
        Assert.Contains("\nMCALL\nG0 Z50\nM5\nM30\n", peck);
        v["Q"] = 0;
        Assert.Contains("MCALL CYCLE81(2,0,2,-12)\n", Program(g, v, GeneratorOutput.Plain, GeneratorControl.Siemens));
    }

    [Theory]
    [MemberData(nameof(Cases), true)]
    public void Parametros_R_fazem_os_mesmos_movimentos_do_programa_pronto(string id, int number)
    {
        ProgramGenerator g = Generators.Generators.ById(id)!;
        var v = Case(g, number);
        string program = Program(g, v, GeneratorOutput.MacroCall, GeneratorControl.Siemens);
        Assert.DoesNotContain("{", program);
        SameMoves(Run(Program(g, v, GeneratorOutput.Plain, GeneratorControl.Siemens), Dialect.Siemens), Run(program, Dialect.Siemens));
    }

    /// <summary>O operador muda um R direto no programa: vale igual a gerar de novo com o valor.</summary>
    [Fact]
    public void Mudar_um_R_no_programa_equivale_a_gerar_com_o_valor()
    {
        ProgramGenerator g = Generators.Generators.ById("circpocket")!;
        var v = Case(g, 0);
        string edited = Program(g, v, GeneratorOutput.MacroCall, GeneratorControl.Siemens).Replace("R3=40 ;", "R3=61.5 ;", StringComparison.Ordinal);
        v["B"] = 61.5;
        SameMoves(Run(Program(g, v, GeneratorOutput.Plain, GeneratorControl.Siemens), Dialect.Siemens), Run(edited, Dialect.Siemens));
    }

    [Theory]
    [InlineData("bhc", "R4=6 ", "R4=6.5 ")]
    [InlineData("grid", "R5=20 ", "R5=0 ")]
    [InlineData("pocket", "R3=30 ", "R3=10 ")]
    [InlineData("facing", "R8=-1 ", "R8=0 ")]
    [InlineData("slot", "R9=10 ", "R9=11 ")]
    [InlineData("circpocket", "R9=1 ", "R9=0 ")]
    [InlineData("helixhole", "R3=14 ", "R3=21 ")]
    [InlineData("threadmill", "R4=10 ", "R4=14 ")]
    [InlineData("threadmill", "R8=0 ", "R8=2 ")]
    public void Parametro_invalido_para_sem_mover(string id, string from, string to)
    {
        ProgramGenerator g = Generators.Generators.ById(id)!;
        string program = Program(g, Case(g, 0), GeneratorOutput.MacroCall, GeneratorControl.Siemens);
        Assert.Contains(from, program);
        Assert.Empty(Run(program.Replace(from, to, StringComparison.Ordinal), Dialect.Siemens));
    }

    /// <summary>Rótulo com 2 a 8 caracteres e destino existente na direção do salto: aceito também nos comandos Siemens mais simples.</summary>
    [Theory]
    [MemberData(nameof(Cases), true)]
    public void Saltos_tem_rotulo_curto_e_na_direcao_certa(string id, int number)
    {
        ProgramGenerator g = Generators.Generators.ById(id)!;
        string[] lines = Program(g, Case(g, number), GeneratorOutput.MacroCall, GeneratorControl.Siemens).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var jump = System.Text.RegularExpressions.Regex.Match(lines[i], @"GOTO([FB]) (\w+)$");
            if (!jump.Success)
            {
                continue;
            }

            string label = jump.Groups[2].Value;
            int target = Array.IndexOf(lines, label + ":");
            Assert.InRange(label.Length, 2, 8);
            Assert.True(jump.Groups[1].Value == "F" ? target > i : target >= 0 && target < i, lines[i]);
        }
    }
}
