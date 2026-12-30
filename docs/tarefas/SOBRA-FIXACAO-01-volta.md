## SOBRA-FIXACAO-01: relatório
**Base:** `dev` em 80d9a06 (PR 411 dentro). Ficha aprovada pelo Igor em 29/12/2026.

**Feito:** o sobremetal do contorno por fora chega à fixação seguinte com a medida digitada (N24). Antes, um sobremetal menor que duas células da grade virava zero: na F3, 0,5 mm chegava como 140 × 90, e o certo é 141 × 91.
- A medida do lado agora vem do contorno: peça mais sobremetal, na altura que ele cortou.
- Contorno dividido em duas fixações: vale o lado que ficou mais para fora, até um acabamento passar na altura toda.
- Sem contorno no lado, a conta é a de antes. Na dúvida, vale a medida maior.

**Arquivos:** `CamFixtures.cs` (a medida), `LeftoverWall.cs` (novo) e `CarriedStock.cs`. Os dois últimos não estavam na lista da ficha: o contorno em duas metades precisa lembrar o que a fixação anterior deixou, e quem leva isso é a sobra. Percursos, pós, telas e formato do arquivo não mudaram.

**Testes:**
- Suíte do Core: 4.026 aprovados e 2 ignorados (já eram), com o teste mestre (8 G-codes) verde. São 17 casos novos com a peça de 200 × 40 × 20; 12 reprovavam antes da correção.
- F3 (`CncStudio.Step.Tests`, à mão): 49 aprovados e 6 ignorados. São 5 casos novos: 0, 0,3, 0,5, 0,7 e 1 mm.
- Conferido também: peça virada, girada e na mesma posição; um lado só com sobremetal; operação desligada; salvar e abrir.
- Não executados: `.exe` no Windows, máquina.
- Testes alterados: nenhum. G-codes de referência: nenhum mudou.

**Limitações e pendências:**
- Vale para o contorno por fora. Lado deixado por desbaste 3D continua medido pela grade.
- Se o lado com sobremetal for acabado por outra operação que não o contorno, a medida pode continuar com o sobremetal. O erro é para o lado mais seguro.
- O campo "Deixar sobremetal nesta fixação" é das telas novas, em outra ficha.

**Depois da entrega:** PR 412 no `dev` em 29/12 (0e3ba0b), por ordem do Igor e sem os passos abaixo no `.exe`.

**Como validar no `.exe`** (com `tests/pecas-teste/F3/F3.step` e o banco da F3):
1. Abrir a F3 com 2 mm de bruto em cada lado, em cima e embaixo. Aplicar o plano do Assist com o contorno em 23. Em Propriedades do contorno, pôr Sobremetal 0,5.
2. Criar a fixação 2, girar 180° em torno do X e confirmar. Aplicar com o contorno em 8 e pôr Sobremetal 0,5 nele.
3. Criar a fixação 3, girar 180° em torno do X e confirmar. Esperado: bruto de 141 × 91 × 30.
4. Voltar à fixação 2 e trocar o sobremetal para 0. Na fixação 3, esperado: continua 141 × 91, porque a metade da fixação 1 ainda tem 0,5.
5. Trocar também o da fixação 1 para 0. Esperado: 140 × 90 × 30.
