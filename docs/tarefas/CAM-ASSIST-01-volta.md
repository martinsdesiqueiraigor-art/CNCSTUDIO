## CAM-ASSIST-01: relatório
**Base:** `dev` em 0e3ba0b (PR 412 dentro). Ficha e imagens 1 e 2 aprovadas pelo Igor em 29/12/2026.

**S1. Clique na região:** um clique na peça escolhe a região inteira, com fundo e paredes em laranja, e marca a linha dela na árvore. Outro clique no mesmo lugar deixa só a face e abre o menu de operações. Ctrl soma e tira regiões.
- O menu da face agora aparece no segundo clique, porque no primeiro ele cobriria o lugar do segundo. As operações da região ficam no painel, desde o primeiro clique.
- Face fora de região, aresta, Inspecionar, escolher limite e "Pela face" seguem como antes.

**S2. Cores e legenda:** verde para a região já usinada, amarelo para a que abre por outro lado, com o motivo na árvore e no painel. A leitura do já usinado é a do Assist (`PlanDone`).
- Sem certeza, a árvore diz "confira". Quando só uma parte saiu, diz "em parte". Nenhuma das duas fica verde.
- As já usinadas vão para o fim da lista, como na imagem 2.
- Com uma operação escolhida na árvore, o 3D mostra só a cor dela, para não misturar com o verde.

**S3. Escolha por fixação:** cada fixação lembra as suas regiões ao trocar, ao criar outra e ao virar a peça. Não vai para o arquivo. Escolher uma amarela é permitido, e o painel diz por que ela pede outra fixação.

**Diferença para a imagem:** a região disponível continua mostrando por onde abre e a profundidade ("por cima · 10"), como já era. Na imagem 1 essa coluna está vazia.

**Arquivos:** `JobView.*`, com `JobView.RegionMarks.cs` e `JobView.RegionLegend.cs` novos, `MillJobSceneView.cs`, `PartRegions.cs` (só um método que passou a público) e `RegionMarks.cs`, novo no Core, que não estava na lista da ficha: é a regra das cores, separada da tela para ter teste. Percursos, pós, formato do arquivo, Assist, simulação e torno não mudaram.

**Testes:**
- Suíte do Core: 4.035 aprovados e 2 ignorados (já eram), com o teste mestre (8 G-codes) verde. São 9 casos novos.
- Tela, com a F3: 5 testes novos aprovados. Os outros testes de tela: 24 aprovados. 9 não passam neste Linux: 7 pedem o Windows (`user32.dll`) e 2 (`AssistEstrategia01ViewTests`) já falhavam no `dev`.
- F3 no programa aberto, em 1280 × 720, com clique de mouse: Bolsão 1, segundo clique, e Ctrl com Degrau 1 e 2. Na fixação 1, Furo Ø6 e Rebaixo Ø16 nº 1 em amarelo. Na fixação 2, virada, as 10 regiões usinadas em verde e o Rebaixo "em parte", porque a broca Ø8 passou por ele. A volta à fixação 1 mostrou a escolha de antes. Furo Ø6 e Rebaixo foram escolhidos pela linha da árvore.
- Não executados: `.exe` no Windows, peça grande (molde), máquina.
- Testes alterados: nenhum. G-codes de referência: nenhum mudou.

**Limitações:**
- O clique perto de uma aresta escolhe a aresta, como antes. Em região pequena, como o Furo Ø6, aproxime a vista ou use a linha da árvore.
- Com o bruto ou a peça transparente, a cor aparece através da peça, mas o clique vale para a face da frente.
- O verde compara o programado e o simulado. Não diz que a peça foi mesmo cortada. Batida na morsa e no suporte continua não conferida.

**Decisões pendentes:** nenhuma.

**Como validar no `.exe`** (com `tests/pecas-teste/F3/F3.step` e o banco da F3):
1. Abrir a F3 com 2 mm de bruto em cada lado, em cima e embaixo. Clicar no Bolsão 1: fundo e paredes em laranja, linha marcada. Clicar de novo no mesmo lugar: só a face, com o menu.
2. Clicar no Bolsão 1 e, com Ctrl, no Degrau 1 e no Degrau 2: os três em laranja.
3. Na árvore, conferir Furo Ø6 "abre pelo lado X−" e Rebaixo Ø16 nº 1 "abre por baixo", em amarelo.
4. Aplicar o plano do Assist com o contorno em 23. Criar a fixação 2, girar 180° em torno do X e confirmar: o que a fixação 1 usinou fica verde em poucos segundos.
5. Voltar à fixação 1: Bolsão 1, Degrau 1 e Degrau 2 continuam escolhidos.
6. Num trabalho novo com a F3, clicar duas vezes no Bolsão 2 e criar um Bolsão pelo menu.
