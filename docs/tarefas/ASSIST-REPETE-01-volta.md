## ASSIST-REPETE-01: relatório
**Base:** `dev` em bb171dd (PR 406 dentro). Ficha e imagem aprovadas pelo Igor em 29/12/2026.

**Feito:**
1. **S1, Core.** O Assist confere cada parte da peça contra as operações desta fixação e das anteriores, com a peça virada para a posição atual. Pronta só com duas provas: a operação que a fez e a simulação sem material ali.
2. **S2, Core.** A parte pronta sai do plano. Em dúvida ou feita pela metade, continua sugerida, com aviso. Sem a simulação, sugere tudo e diz que não conferiu. Mudou uma operação anterior, o plano vence.
3. **S3, tela.** Sugerir mostra "✓ já usinado na fixação 1" com "Não fazer de novo" marcada, e dá para escolher outra estratégia. Revisar lista o que já foi feito, sem contar como falta. O contorno ganhou cartão.
4. **Documentos.** Plano mestre com a ordem do Assist pedida pelo Igor, decisões, lista de defeitos (N15 e N16) e a página do Assist.

**Mudou junto:** os T ocupados e o banco da peça agora contam as ferramentas de todas as fixações. Antes contavam só as da aberta, e o banco criado na 2ª ficaria sem as da 1ª.

**Arquivos:** `src/CncStudio.Core/Assist/` (`PlanDone.cs` novo, `Planner.cs`, `PlanChoice.cs`, `PlanStamp.cs`), `AssistView*.cs`, `JobView.axaml.cs`, `MainWindow.Modules.cs`, testes, peça `tests/pecas-teste/REPETE/` e documentos.

**Testes:**
- Aprovados: suíte do Core, 3.945 aprovados e 2 ignorados (já eram), com o teste mestre (8 G-codes) e as peças F1 e T1. Novos: 21 em `AssistRepete01Tests` e 1 de tela em `AssistRepete01ViewTests`.
- Peça F1 na tela, sem o Windows: na mesma fixação, 7 partes fora do plano (9 s, por causa do bolsão adaptativo); virada 180°, os 4 furos Ø9, o Ø20 e o contorno ficaram fora (3 s). Esse teste achou um caso que a primeira versão não conferia, a fixação recém-criada ainda sem zero. Corrigido, com teste.
- Reprovados: 5 testes de tela antigos falham neste Linux, e falham igual no `dev` sem esta mudança: `LoteB2ViewTests.Trabalho_novo…` (pede o Windows), `ZerosPorLadoViewTests.Do_zero…`, `CodeFixacoesViewTests.Sem_a_linha…` e `LoteA01ViewTests.N2…` (este às vezes passa). Rodar no Windows. O quinto é `AssistEstrategia01ViewTests`: espera a broca e depois a fresa, e o plano escolhe só a fresa, também no `dev`. Pode ser o teste que ficou velho; não mudei, porque a ficha não autoriza.
- Não executados: `.exe`, STEP pela tela (usei STL), peça T1 pela tela (o torno não mudou) e máquina.
- Testes alterados: nenhum. G-codes de referência: nenhum mudou.

**Limitações e pendências:**
- Só compara o programado e o simulado. Não sabe se a peça foi cortada nem a medida real.
- Vale para a fresa, com a peça em STEP ou STL. No plano por DXF, nada mudou.
- Virada a peça, o que só abre pelo outro lado (furo cego, rebaixo) ainda aparece no Revisar como "Fora do plano: furo(s) fechado(s) por cima", mesmo já feito. Vem da leitura do STEP, que é da etapa 2.
- N16, aberto: janela passante quadrada não vira operação nem aviso. Também é da etapa 2.

**Como validar no `.exe`:** peça em `tests/pecas-teste/REPETE/` (200 × 40 × 20, em STL). Copiar os três arquivos para uma pasta só.
1. CAM → Ferramentas → Importar banco → `REPETE.casillas-ferramentas`, e deixar o banco ativo. Abrir `REPETE.casillas-job`. Esperado: 2 fixações, a 1ª com 6 operações.
2. Abrir a fixação 2 e ir ao Assist: fonte "Peça STEP do Trabalho", material Alumínio 6061, Sugerir plano. Esperado: "3 partes ficam fora do plano", cartões "2 furos Ø10", "Furo Ø30 passante" e "Contorno da peça" com "✓ já usinado na fixação 1", e "Nada a sugerir nesta posição".
3. Clicar em "Contorno, fresa Ø10". Esperado: o plano fica com 1 operação e o cartão diz "repete o que já foi feito". Em Revisar, "Já usinado, não entra no plano" lista os furos.
4. Na fixação 1, operação 1, trocar o Ø da broca para 9,8. Voltar à fixação 2 e ao Assist. Esperado: o plano vence com "mudou o que já foi usinado". Sugerir de novo: o furo Ø10 volta com "Confira a medida", e o contorno volta a ficar fora. Se o CAM só aceitar ferramenta do armário, desligar a operação 1 no lugar: o furo volta sem aviso.
5. Voltar a operação 1 ao normal, abrir a fixação 1 e sugerir. Esperado: 5 partes fora, "já usinado nesta fixação".
6. Repetir com a F1 em STEP: "+ Fixação", virar 180° e sugerir. Esperado: 4 furos Ø9, furo Ø20 e contorno fora do plano.
