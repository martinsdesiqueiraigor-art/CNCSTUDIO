## CAM-TELA-01: relatório
**Feito:**
- Fatia 1: árvore da fresa em duas partes (peça e fixação em cima, operações embaixo), cada uma com a sua rolagem; divisória que se arrasta e parte de cima que recolhe. A geometria usada pela operação escolhida fica em azul, com "op. N". Recolher e Expandir valem para tudo o que há em cada parte; no torno, o mesmo conserto.
- Fatia 2: faixa da fresa em uma linha; em 1280 px cabe sem rolar e nenhum botão saiu.
- Fatia 3: tempo em uma linha (faixa estreita mostra só o número) e avisos recolhidos em uma linha; erro grave aparece nela, com a operação e o texto.

**Causa do Expandir:** o botão só mexia nas pastas criadas em "Novo grupo". Em trabalho sem pasta, não fazia nada.

**Arquivos:** `src/CncStudio.App/Modules/`: `CamTreePair.cs` (novo), `CamTree`, `CamShell`, `CamTimeline`, `AvisosConsole`, `CamView`, `JobView*`, `LatheJobView.Tree.cs` (só o Expandir); `MainWindow.Modules.cs`; `Settings/AppSettings.cs`. Core sem mudança.

**Medido com a F1 em 1280×720 (altura em px):**
| | Antes | Agora |
|---|---|---|
| Vista 3D | 312 | 478 |
| Faixa | 91 | 42 |
| Tempo | 57 | 34 |
| Avisos | 125 | 31 (143 abertos; a vista fica com 366) |

Expandir na F1: em cima 37 itens abertos e nenhum fechado, embaixo 16 e nenhum. Na T1 do torno: 13 abertos e nenhum fechado (antes de clicar, 12 fechados).

**Testes:**
- Aprovados: suíte do Core uma vez, 3481 (2 pulados, que já eram). Depois dela só mudou medida de tela no App, sem tocar no Core.
- Reprovados: nenhum
- Não executados: `CncStudio.Step.Tests` (sem mudança no STEP)
- Teste mestre (8 G-codes): verde, dentro da suíte
- Testes alterados: nenhum
- Testes novos: nenhum; a mudança é só de tela e foi conferida com o app sem tela (F1 e T1) e fotos.

**Limitações e pendências:**
- Não conferido aqui: arrastar a divisória com o mouse, a divisória e o recolhido voltarem depois de fechar e abrir o programa, arrastar operações e grupos na árvore nova, e o .exe do Windows.
- A operação escolhida continua abrindo os detalhes sozinha (regra anterior); na imagem aprovada ela aparecia fechada.
- A lista de cima só vai até a geometria usada quando "Peça" está aberta.
- O torno segue com a tela antiga; a tela nova nele é ficha própria.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` no CAM, fresa, aba Operações.
1. Expandir em cima e embaixo: tudo abre; Recolher fecha.
2. Com a peça aberta, clicar na operação 6: "Fundo 20 × 15" fica azul, com "op. 6".
3. Arrastar a divisória, recolher "Peça e fixação", fechar e abrir o programa: volta igual.
4. Arrastar uma operação para outra posição na árvore: a ordem muda como antes.
5. Clicar em "Avisos": a lista abre; clicar de novo, volta a uma linha.
