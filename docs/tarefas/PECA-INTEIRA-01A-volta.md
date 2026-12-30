## PECA-INTEIRA-01A: relatório
**Base:** `dev` em 83dd516 (PR 410 dentro). É o PR 1 da ficha `PECA-INTEIRA-01`, aprovada pelo Igor em 29/12/2026 com as imagens e as três recomendações.

**Feito:**
1. **Faceamento.** Com sobra em cima no bruto, é a primeira operação do plano, em qualquer fixação. Cobre o bruto todo e passa 1 mm em cada lado, para não ficar filete na beirada. Usa a maior fresa de facear ou de topo do armário com o cadastro completo. "Não facear" recusa, e o plano avisa da sobra. A altura vem do bruto do Trabalho, sem campo para digitar.
2. **Já usinado depois de facear.** O plano confere o que já foi feito como se a sobra de cima já tivesse saído. Na F3 virada, os furos, a janela e o Ø24 não voltam. O faceamento já feito também não se repete.
3. **Texto dos furos.** "1 de 2" virou "só o do Rebaixo Ø16 nº 1, passante". Sem região vizinha, diz a posição.
4. **Medida da sobra (N23).** Depois do contorno em duas metades, a fixação 3 da F3 recebe 30 × 90 × 140. Antes, a medida saía com os 2 mm de cada lado que já tinham sido cortados.
5. **Documentos:** PLANO-MESTRE, ARQUITETURA, `produtos/assist.md`, lista de defeitos (C9 e N23) e ficha.

**Arquivos:** `src/CncStudio.Core/Assist/` (`Planner`, `PlanDone`, `PlanReview`, `PlanStamp`, `PlanChoice`), `src/CncStudio.Core/Cam/CamFixtures.cs` (só a medida da sobra), `AssistView.Plan.cs`, `AssistView.PathCheck.cs`, testes e documentos. Percursos, pós e formato do arquivo não mudaram.

**Testes:**
- Suíte do Core: 4.009 aprovados e 2 ignorados (já eram), com o teste mestre (8 G-codes) verde. São 13 testes novos, com um bloco.
- F3 (`CncStudio.Step.Tests`, à mão): 44 aprovados e 6 ignorados. São 5 testes novos.
- Telas do Assist e das fixações, no Linux: 7 aprovados e 2 reprovados. Os dois (`AssistEstrategia01ViewTests`) reprovam igual no `dev`, sem esta mudança. Não mexi neles.
- F3 pela tela, no Linux, com bruto de 144 × 94 × 34: sugerir, revisar e aplicar nas fixações 1 e 2, com o contorno digitado em 23 e em 8 mm. A fixação 1 ficou com 14 operações e a 2 com 3 (Faceamento, Rebaixo Ø16 nº 1 e Contorno). Nas duas: nenhum aviso grave, rápido no material, corte na peça ou descida a prumo em material cheio. O programa das duas saiu com um M00.
- O teste da medida da sobra reprova sem a correção.
- Não executados: `.exe` no Windows, máquina.
- Testes alterados: nenhum. G-codes de referência: nenhum mudou.

**Limitações e pendências:**
- O contorno dividido ainda é digitado à mão no Revisar. O plano que divide sozinho é o PR 2.
- O faceamento vale para peça em STEP ou STL. No DXF o plano é o de antes (DXF está fora da ficha).
- A fresa é escolhida só pelo tamanho. O Assist não avalia potência nem rigidez.
- Batida na morsa continua não conferida.
- A broca Ø6 do banco da F3 fica para o PR 2, que é quem usa a fixação 3.

**Teste na tela dispensado:** em 29/12 o Igor mandou mesclar sem o teste no `.exe`. Os 5 passos abaixo ainda não foram vistos no Windows.

**Como validar no `.exe`** (com `tests/pecas-teste/F3/F3.step` e o banco da F3):
1. No Trabalho fresa, abrir a F3 e pôr o bruto com 2 mm de sobra em cada lado, em cima e embaixo. No Assist, Sugerir. Esperado: "1. Faceamento" com "Facear, fresa Ø16 · recomendada", e os dois cartões dos furos Ø8 dizendo de qual rebaixo é cada um.
2. Clicar em "Não facear" e voltar para "Facear". Esperado: o plano é refeito, e sem facear aparece o aviso dos 2 mm.
3. No Revisar, preencher as alturas (50, 2 e 0), a saída e o contorno com 23. Aplicar. Esperado: 14 operações, e nenhuma descida a prumo em material cheio.
4. Criar a fixação 2, girar 180° em torno do X, confirmar e Sugerir. Esperado: só Faceamento, Rebaixo Ø16 nº 1 e Contorno entram; os furos, a janela e o Ø24 aparecem como já usinados na fixação 1.
5. Aplicar com o contorno em 8 e criar a fixação 3, girada em Y +90°. Esperado: bruto de 30 × 90 × 140.
