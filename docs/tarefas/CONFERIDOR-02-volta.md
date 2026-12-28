<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoF7aBuhBgjkXRHcJKCjNugK)_

## CONFERIDOR-01, PR 2: relatório
O conferidor de percurso do PR 392 agora também no Code do desktop e no Assist. Ficha e imagens: `docs/tarefas/CONFERIDOR-01.md`. Base: `dev` em 75d1368. Ramo: `claude/project-thread-b3tfu6` (a sessão na nuvem só grava nele; a ficha dizia `ajuste-CONFERIDOR-02`).

**Feito, por fatia:**
1. **Code.** Ao abrir ou mudar o programa, a conferência roda até o fim fora da tela, sem esperar o play. G00 no material entra em Erros, no topo da lista, na margem do editor e na barra de baixo; o clique leva à linha. A linha PERCURSO diz o que foi conferido e o que não foi, com o motivo ao passar o mouse. A mesma linha não aparece mais duas vezes (o antigo "possível colisão" sai quando o conferidor já acusou).
2. **Assist.** O Revisar mostra o cartão "Conferência do percurso" antes de aplicar, com o nome da operação. É o conferidor do CAM numa cópia do Trabalho; o Trabalho aberto não muda e o Aplicar não trava.

**Regras que a ficha não detalhava:**
- **Bruto sem posição no programa** (sem "EM X… Y… Z…" nem "Z0 NO TOPO"): o Code deduz a posição pelo corte. Aí o G00 só é erro se também andar abaixo de Z0; senão é o aviso "G00 pode entrar no material: confira o bruto". A descida a prumo fica "não conferida". Sem isso, dois exemplos da Academy abririam com erro falso.
- **Assist sem bruto no Trabalho:** o desbaste de resto não pode ser calculado. As outras operações são conferidas contra a peça, e o cartão diz o que ficou de fora.
- **Descida a prumo no Code** é aviso, não erro. Sem o tipo da ferramenta no programa ou no Setup, não é conferida.

**Arquivos:** no Core, `PathCheck.Code.cs`, `PathProblems.cs`, `PlanPathCheck.cs` (novos), `PathCheck.Plunge.cs`, `CamHandoffProgram.cs`, `ProgramStock.cs` e `DiagnosticAdvice.cs`. No App, `MainWindow.PathCheck.cs`, `AssistView.PathCheck.cs` (novos), `MainWindow*`, `GraphicsPanel.axaml.cs`, `AssistView*`, `CamView.axaml.cs`, `JobView.axaml.cs` e `JobView.Geometry.cs`. Gerador, pós, formato do trabalho, CAM do torno e tela do Code web não mudaram.

**Testes:**
- Aprovados: suíte do Core inteira, em 3 partes ao mesmo tempo: 3719. Reprovados: nenhum. Ignorados: 2.
- Teste mestre (8 G-codes): verde. Nenhum programa de referência mudou.
- Novos: `Conferidor01CodeTests` e `Conferidor01AssistTests`.
- Testes antigos alterados: nenhum.
- **Alarme falso:** o conferidor do Code rodou nos programas de `samples/` e de `tests/` (152). G00 em Erros em 7: os 6 programas sintéticos de teste, que voltam em G00 na altura do corte, e `CHAVETA.mpf`, que desce em G00 depois de cortar e não traz o Ø da ferramenta (foi usado o padrão). Outros 3 saem como aviso: `acad-m1-a01`, `acad-m1-a02` e o torno `11_G73`, sem posição do bruto.
- `tests/CncStudio.App.Tests` (fora da .sln): 2 aprovados e 8 reprovados na nuvem, a mesma contagem do `dev`. Seis precisam do Windows; os 2 do `AssistEstrategia01ViewTests` já estavam quebrados.

**Tempo da conferência, na nuvem (fora da tela):**

| Caso | Tempo |
|---|---|
| Code, F1 (6.322 movimentos) | cerca de 0,5 s |
| Code, programa de 201 mil movimentos | 0,7 s |
| Assist, plano da F1 | 1,7 a 2,5 s |

**Conferido na tela (Linux, 1280×720):** programa com G00 no material abre com Erros (1), e o clique vai à linha 14. F1 abre com um aviso real (desce 8,2 mm a prumo) e T1 sem nada. No Assist, a F1 com o Degrau 2 mm mais fundo mostra "Corta 2 mm abaixo da peça"; depois de aplicar, o CAM acusa a mesma operação.

**Limitações e pendências:**
- Não testado: `.exe` do Windows, máquina real e STEP aberto direto (a peça foi a F1 em STL). O projeto Web não foi compilado aqui; a Prévia do `dev` compila depois do merge.
- Peça girada (4º eixo) não é conferida no Code. Peça, porta e fixação ficam sempre "não conferido" lá: o programa não traz essas medidas.
- O primeiro G00 só é conferido no ponto de chegada, e só quando o programa já deu todos os eixos: de onde a ferramenta vem não se sabe.
- No Assist, a F1 mostra Bolsão 1 e Bolsão 3 descendo 2 mm a prumo. É real e só avisa; corrigir o percurso é outra ficha.
- Diferença da imagem: na aprovada, a descida a prumo aparece ✓ num programa sem a posição do bruto; aqui sai "não conferido".

**Como validar no `.exe`:**
1. No Code, abrir `tests/CncStudio.Core.Tests/Optimizer/fixtures/gerais/raster-with-comments.nc`. Sem apertar play, aparece Erros (3).
2. Abrir a lista: as linhas GRAVE vêm primeiro e o clique leva à linha. Embaixo, a linha PERCURSO.
3. Trocar os três G00 por G01 com F100: os erros do percurso somem.
4. No CAM, abrir a peça F1 sem operações. No Assist, sugerir pelo STEP e completar o Revisar: o cartão aparece sem ✕.
5. Aumentar o Degrau de 10 para 12: aparece "✕ Degrau · Corta 2 mm abaixo da peça". Aplicar: o CAM trava o Gerar.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvPukzkcVp85a12uiu
