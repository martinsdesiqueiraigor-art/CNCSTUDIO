## CAM-LOTE-B1: relatório
Primeira parte do lote B do [plano mestre](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/blob/dev/docs/PLANO-MESTRE.md). Sem ficha: a ordem do Igor foi dada na conversa, em 29/12/2026. Base: `dev` em f641753.

**Feito:**
1. **A5, giro do 4º eixo.** Antes de cada mudança de ângulo o Z sobe ao limite (Fanuc `G91 G28 Z0` e `G90`; Siemens `G0 G53 Z0 D0`), gira, posiciona X e Y e só então desce, com `G43 H` (ou `D1`) de novo. Vale também para a volta a zero. A subida da troca de ferramenta é aproveitada. No texto no cilindro, só antes do primeiro giro e no fim. O programa do 3+2 não mudou.
2. **A10.** O aviso do texto no cilindro mostra o Z da superfície: "Z25 (centro do eixo Z0 + raio 25)".
3. **B5.** G41 para G42, ou o contrário, sem G40 no meio: erro na linha. O texto diz que o Casillas não confere essa troca, não que a máquina recusa. O desenho passa a usar o lado novo.
4. **B6.** Rasgo mais estreito que a fresa e degrau menor que o raio dela, com G41/G42: aviso na linha.
5. **C5.** O Assist não diz mais que nada entra no mordente. Diz "Entrada no mordente: não conferida".

**Ângulo:** sai com até 3 casas (`A12.345`, `A-0.001`, `A359.999`), com teste.

**Arquivos:** `CamPost.cs`, `RotaryWrap.cs`, `ViseCheck.cs`, `MachineExecutor.cs` e `PathPostProcessing.cs`, todos no Core.

**Testes:**
- Os novos (`LoteB1GiroTests`, `LoteB1CompensacaoTests`) falharam antes da correção e passam agora. Usam o cubo `CUBO-AB`, com eixo A e B, a −90° e a +90°, com o centro em Z−25.
- Suíte do Core inteira, uma vez, em 3 partes ao mesmo tempo: 3.840 aprovados, 3 reprovados, 2 ignorados (já eram). Os 3 reprovados fixavam a ordem antiga do giro. Depois do ajuste, as partes atingidas rodaram de novo e passaram, com o teste mestre (8 G-codes).
- Testes automáticos de tela do Windows (`CncStudio.App.Tests`): não rodados. Nenhum arquivo da tela mudou.
- No `.exe` (compilação local de dee57de), pelo Claude, em 29/12: os cinco itens passaram. `CUBO-A` a −90° e a +90°, gerado no CAM e simulado no Code com 0 erros; aviso do cilindro com "Z-5 (centro do eixo Z-25 + raio 20)"; B5 com erro na linha do G42; B6 com aviso no rasgo e no degrau; morsa "não conferida", com um desenho e bruto de 70 × 50 × 20 no lugar da F1 em STEP. O eixo B e o Siemens foram vistos só nos testes do Core.

**Programas de referência trocados** (decisão de 24/12 e ordem de 29/12):
| Arquivo | O que mudou |
|---|---|
| `F1-lateral.nc` e `F1-unico.nc` | Só a ordem: `G0 B-90.` vem antes de X e Y, com o Z no limite. `G0 B0.` vem depois da subida e da troca, não antes |
| `fresa-texto-cilindro.nc` | O primeiro giro (`G0 A5.524`) vem antes de X e Y. O contorno a A90, com a mesma ferramenta, ganhou a subida ao limite. `D0` na subida e `D1` na descida |

**Testes antigos alterados**, todos por mudança pedida nesta tarefa:
- `ViseCheckTests`: a frase nova da morsa, em 3 conferências.
- `RotaryZeroAtEndTests`: `D0` na subida do Siemens antes do A0.
- `SimUnica01ConferenciaTests` e `SimUnica01CodeCamTests`: a batida de propósito era montada sobre a ordem antiga. Continuam testando um programa que gira com a broca dentro da peça.

**Limitações e pendências:**
- Nada rodou em máquina. O `D0` e a volta do `G43 H` precisam ser conferidos no ar.
- A troca de ferramenta do Siemens sem giro continua com `G0 G53 Z0`, sem `D0` (A20, suspeita).
- Placa, castanhas, contraponto e dispositivo: não conferidos.
- B6 olha trechos vizinhos do contorno. Paredes próximas em partes distantes do percurso não são vistas.
- B5 e B6 valem para a fresa. No torno, G41/G42 segue como antes (B14).
- A barra Ø50, o centro por trabalho e a conferência da quina ficam para o B2.

**Como validar:** `ROTEIRO.md` em `C:\Projetos\_teste-lote-b1`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
