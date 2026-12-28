<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoF7aBuhBgjkXRHcJKCjNugK)_

## CONFERIDOR-01, PR 1: relatório
Conferidor único de percurso no Core e no CAM da fresa. Ficha e imagens: `docs/tarefas/CONFERIDOR-01.md`, aprovadas pelo Igor em 27/12 ("Aprovar, grave trava"). Base: `dev` em a711dd3. Ramo: `claude/project-thread-b3tfu6` (a sessão na nuvem só grava nele; a ficha dizia `ajuste-CONFERIDOR-01`). O Code e o Assist ficam para o PR 2.

**Feito, por fatia:**
1. **Conferidor no Core.** Sete perguntas, cada uma conferida, com problema ou não conferida, com operação, linha e ponto. Rápido no material e porta passaram para ele. Sem dado nunca sai ✓.
2. **Corte contra a peça.** Com peça 3D, movimento por movimento; só com DXF, contra o contorno. Chanfro, furo de centro e rosca viram Conferir. Ferramenta sem forma no armário, peça girada e contorno sobre a linha ficam "não conferido".
3. **Programa igual à trajetória e descida a prumo.** O programa é lido de volta e comparado com a trajetória calculada, em Fanuc e Siemens. A descida a prumo em material cheio é Conferir.
4. **Tela.** Grupo "Conferência do percurso" no Validar, com "Ir ao armário" e "Ver no 3D". A barra só fica verde sem nada em aberto; senão, "Pode gerar · 5 para conferir · 2 não conferidos". Enquanto confere, o Gerar espera.
5. **Trava.** Aviso grave troca o botão por "Liberar e gerar…", que mostra os avisos e pede a marca. A liberação vale só para aquele programa, não vai para o arquivo do trabalho e sai na folha de setup. Qualquer mudança trava de novo.

**Arquivos:** no Core, `PathCheck*.cs`, `PathProgram.cs`, `PathReport.cs`, `PathRows.cs`, `CamGate.cs`, `CamWarnings*.cs` e `CamJobValidation.Simulation.cs`. No App, `ReleaseDialog.cs`, `JobView.Release.cs`, `JobView.Warnings.cs`, `JobView.Validar.cs`, `JobView.Stock.cs`, `JobView.Tree.cs`, `JobView.axaml.cs`, `JobBar.cs`, `AvisosConsole.List.cs` e `CamView.axaml.cs`.

**Testes:**
- Aprovados: suíte do Core inteira, em 3 partes ao mesmo tempo: 3710. Reprovados: nenhum. Ignorados: 2.
- Teste mestre (8 G-codes): verde. Nenhum programa de referência mudou.
- Novos: `Conferidor01Tests`, `Conferidor01CutTests`, `Conferidor01ProgramTests` e `Conferidor01ScreenTests`.
- **Alarme falso:** o conferidor rodou nos 313 programas diferentes que a suíte do Core gera. Dois alarmes falsos apareceram (F1-lateral e F1-unico, no giro do eixo) e foram corrigidos; depois disso os testes dessas peças passaram, mas a varredura inteira não foi repetida. Grave só nos casos errados de propósito.
- `tests/CncStudio.App.Tests` (fora da .sln): 2 aprovados e 8 reprovados na nuvem, os mesmos 8 reprovados no `dev` sem esta mudança. Seis precisam do Windows (`user32.dll`). Os 2 do `AssistEstrategia01ViewTests` esperam "broca-fresa" e recebem "fresa": já estão quebrados no `dev`, não foram mexidos e merecem conferência.
- **Teste antigo alterado, previsto na ficha:** `CamAvisos01Tests`, só contagem, nível e texto dos avisos (a F1 passou a ter a descida da op. 10 em Conferir, e o porta foi para "não conferido").

**Tempo a mais, na nuvem (limite da ficha: + 0,5 s na F1 e + 4 s no molde grande):**

| Peça | Antes | Agora |
|---|---|---|
| F1 | 0,14 s | 0,32 a 0,38 s |
| F2 | 0,06 s | 0,14 s |
| Molde de teste, 64 mil triângulos | 0,97 s | 1,21 s |
| Molde de teste, 478 mil triângulos | 0,96 s | 3,55 s |

**Conferido na tela (Linux, 1280×720):** F1 e F2 sem grave geram direto. F1 com a op. 8 4 mm mais funda: um grave só nela, trava, Voltar mantém a trava, liberar gera, a folha diz que foi liberado, mudar o Z seguro trava de novo e voltar ao original destrava.

**Limitações e pendências:**
- Não testado: `.exe` do Windows, máquina real, STEP e o tempo no PC do Igor. O projeto Web não foi compilado aqui.
- **Decidido pelo Igor em 27/12 ("Pode deixar assim"):** só o botão Gerar trava. Na aba Código NC, Copiar e "Salvar programa…" continuam livres com aviso grave; o título da aba fica vermelho e diz "1 aviso grave não liberado".
- Invasão lateral abaixo de 0,05 mm não aparece. Morsa, giro do 4º eixo e torno continuam sem conferência.
- Descidas a prumo na F1 (op. 10, 8,2 mm) e na F2 (op. 2 e 3) são reais e só avisam. Corrigir o percurso é outra ficha.
- O passe em Z do adaptativo maior que o corte da fresa continua impedindo de gerar, sem opção de liberar, como antes.

**Como validar no `.exe`:**
1. Abrir `tests/pecas-teste/F1/F1.casillas-job`. A barra diz "Pode gerar", com o que falta conferir, e o Gerar abre o código sem perguntar.
2. Op. 8: Z fundo 4 mm mais fundo. Aparece "1 aviso grave trava o G-code" e o botão vira "Liberar e gerar…".
3. No Validar, "Ver no 3D" leva ao ponto do corte.
4. Liberar com a marca: o código abre. A Folha de setup diz que foi liberado.
5. Mudar qualquer campo: trava de novo. Voltar a op. 8 ao original: gera direto.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvPukzkcVp85a12uiu
