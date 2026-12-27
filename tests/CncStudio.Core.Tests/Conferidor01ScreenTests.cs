using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CONFERIDOR-01, fatias 4 e 5: as linhas do grupo "Conferência do percurso", a barra de baixo e a liberação.</summary>
public class Conferidor01ScreenTests
{
    private static CamWarning W(CamWarningLevel level, string text, PathQuestion? question, params int[] operations) => new(level, text) { Question = question, Operations = operations };

    [Fact]
    public void Linhas_do_grupo_na_ordem_com_operacao_e_motivo()
    {
        CamWarning[] list =
        [
            W(CamWarningLevel.Grave, "Corta 4 mm abaixo da peça", PathQuestion.Cut, 7),
            W(CamWarningLevel.Check, "Desce 8,2 mm a prumo em material cheio", PathQuestion.Plunge, 9),
            W(CamWarningLevel.Check, "Desce 3 mm a prumo em material cheio", PathQuestion.Plunge, 1),
            W(CamWarningLevel.Check, "Sobram 24 mm³", null, 6),
            W(CamWarningLevel.NotChecked, "Porta não conferido: falta Ø do porta e balanço (F1 a F6)", PathQuestion.Holder) with { Target = CamWarnings.CabinetTarget },
            W(CamWarningLevel.NotChecked, "Morsa: não conferido (o trabalho não tem as medidas dela)", PathQuestion.Fixture),
            W(CamWarningLevel.Ok, "G00 no material: nenhum (programa simulado)", PathQuestion.Rapid),
            W(CamWarningLevel.Ok, "Programa igual à trajetória", PathQuestion.Program),
        ];
        Assert.Equal(
            [
                "Ok | Rápido no material: nenhum | ", "Grave | Corte na peça pronta: op. 8 | ", "Ok | Programa igual à trajetória | ", "Check | Descida a prumo: op. 2 e 10 | ",
                "NotChecked | Porta-ferramenta: não conferido | Falta Ø do porta e balanço (F1 a F6)", "NotChecked | Morsa: não conferido | O trabalho não tem as medidas dela",
            ],
            PathRows.Of(list).Select(r => $"{r.Level} | {r.Text} | {r.Note}"));
        Assert.Equal(CamWarnings.CabinetTarget, PathRows.Of(list)[4].Target);
    }

    [Fact]
    public void Pergunta_com_problema_ou_sem_conferir_nunca_leva_o_certo()
    {
        // o conferidor não achou nada, mas a altura do material acusou: a linha não pode dizer "nenhum"
        Assert.Equal(["Corte na peça pronta: op. 1"], PathRows.Of([W(CamWarningLevel.Ok, "Corte na peça pronta: nenhum", PathQuestion.Cut), W(CamWarningLevel.Grave, "Cortou 5 mm³ além da peça", PathQuestion.Cut, 0)]).Select(r => r.Text));
        Assert.Equal([CamWarningLevel.Grave, CamWarningLevel.NotChecked],
            PathRows.Of([W(CamWarningLevel.Grave, "Corta 1 mm abaixo da peça", PathQuestion.Cut, 0), W(CamWarningLevel.NotChecked, "Corte na peça pronta: não conferido (op. 2: peça girada)", PathQuestion.Cut)]).Select(r => r.Level));
    }

    [Fact]
    public void Barra_so_fica_verde_sem_nada_em_aberto_e_grave_trava_ate_liberar()
    {
        CamWarning check = W(CamWarningLevel.Check, "Sobram 24 mm³", null, 6), blind = W(CamWarningLevel.NotChecked, "Morsa: não conferido", PathQuestion.Fixture);
        CamWarning grave = W(CamWarningLevel.Grave, "Corta 4 mm abaixo da peça", PathQuestion.Cut, 7), reminder = W(CamWarningLevel.Reminder, "Explica", null, 0);
        Assert.Equal(new CamGate("ok", "Pronto para gerar · 13 operações", true, false), CamGate.Of([reminder], false, false, 13));
        Assert.Equal(new CamGate("pending", "Pode gerar · 1 para conferir · 1 não conferido", true, false), CamGate.Of([check, blind, reminder], false, false, 13));
        Assert.Equal(new CamGate("bad", "1 aviso grave trava o G-code", true, true), CamGate.Of([grave, check], false, false, 13));
        Assert.Equal(new CamGate("bad", "Liberado com 1 aviso grave · 1 para conferir", true, false), CamGate.Of([grave, check], false, true, 13));
        Assert.Equal(new CamGate("neutral", "Conferindo o percurso…", false, false), CamGate.Of([grave], true, true, 13));
    }

    [Fact]
    public void Liberacao_vale_so_para_o_mesmo_programa_trabalho_e_avisos()
    {
        CamWarning grave = W(CamWarningLevel.Grave, "Corta 4 mm abaixo da peça", PathQuestion.Cut, 7), other = W(CamWarningLevel.Grave, "Porta-ferramenta encosta no material", PathQuestion.Holder, 2);
        CamRelease release = CamRelease.Of("O1", "{}", [grave]);
        Assert.True(release.Holds("O1", "{}", [grave], false));
        Assert.False(release.Holds("O2", "{}", [grave], false));
        Assert.False(release.Holds("O1", "{ }", [grave], false));
        Assert.False(release.Holds("O1", "{}", [grave, other], false));
        Assert.True(release.Holds("O1", "{}", [], true)); // a mesma conferência refeita
        Assert.Equal("G-code liberado com 1 aviso grave", release.SheetNote);
    }
}
