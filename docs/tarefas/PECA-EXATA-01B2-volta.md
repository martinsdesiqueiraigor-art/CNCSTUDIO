## PECA-EXATA-01B2: relatório
**Base:** `dev` em fc8043e (PR 408 dentro). Ficha e imagens aprovadas pelo Igor em 29/12/2026. É o segundo e último PR da ficha: a peça virada, os nomes e o porquê nas telas.

**Feito:**
1. **Fatia 4, peça virada (imagem 2).** Na etapa Sugerir, o que não abre por cima aparece numa lista, com o nome fixo, por onde abre agora e se já foi usinado, em qual fixação e operação. O que já saiu noutra posição não volta ao plano com a peça deitada.
2. **Fatia 5, nomes e porquê (imagens 1 e 3).**
   - **Assist:** o cartão mostra nome, medidas, por onde abre, Renomear e uma linha "Por quê", só com a regra usada (Ø, canto, alcance ou o que cabe).
   - **CAM:** em Peça, o grupo "Regiões a usinar" traz os mesmos nomes. Clicar escolhe o fundo da região na peça, e o painel Geometria mostra o nome, as medidas e Renomear.
   - **Nome digitado:** vale nas duas telas e em todas as fixações, e fica salvo no trabalho, preso ao lugar da região na peça. Se o arquivo da peça mudar e a região não for achada, as duas telas avisam e dá para descartar o nome.
3. **Fatia 6, fechamento.** F3 gerada pela tela, com o conferidor ligado, numa fixação e em duas. Documentos em dia: C8 corrigido, C7 e N16 a N20 sem "em rascunho".

**Formato do `.casillas-job`:** um campo opcional, `regionNames`. Sem nome digitado o arquivo sai sem ele, igual ao de hoje.

**Arquivos:** `src/CncStudio.Core/Cam3D/` (`PartRegions.cs`, `RegionNames.cs` novo), `src/CncStudio.Core/Assist/` (`PlanRegions.cs` novo, `Planner.cs`, `PlanChoice.cs`, `PlanDone.cs`, `PlanReview.cs`, `PlanStamp.cs`, `StepPlanSource.cs`, `QuoteProgram.cs`), `src/CncStudio.Core/Cam/` (`CamJob.cs`, `CamJobJson.cs`, `CamFixtures.cs`, `CamFixtureChain.cs`), telas `JobView.Regions.cs` e `RegionNameLine.cs` (novos), `JobView.PartTree.cs`, `JobView.Part3D.cs`, `JobView.Geometry.cs`, `AssistView.*`, testes e documentos. Nas fixações, só a cópia do campo dos nomes: o comportamento não mudou.

**Testes:**
- Aprovados: suíte do Core, 3.982 aprovados e 2 ignorados (já eram), com o teste mestre e as peças F1 e T1. 14 testes novos no Core, para os nomes e o campo do arquivo.
- F3 em STEP (à mão, no Linux; não rodam no GitHub, porque o Core não lê STEP): `CncStudio.Step.Tests`, 39 aprovados e 6 ignorados (os da ponte). Conferem a lista da peça virada e deitada, os nomes iguais no cartão, na operação e no CAM, o porquê e o nome digitado nas posições giradas.
- Tela (`CncStudio.App.Tests`, no Linux): o teste novo renomeia no cartão do Assist, salva, abre de novo e acha o nome no CAM: aprovado. Dos outros, 18 aprovados e 11 reprovados. **Os mesmos 11 reprovam no `dev`** (rodados lá para comparar): 7 pedem uma DLL do Windows (`user32.dll`).
- **Gerar pela tela, com o conferidor (F3, tela do programa sem o Windows):** fixação 1, 16 operações, nenhum aviso grave, nenhum rápido no material, nenhum corte na peça pronta e "programa igual à trajetória". Fixação 2 virada 180°, com o rebaixo de baixo: programa único com um M00, nenhum aviso grave.
- Janela olhada por baixo no 3D: aberta de um lado ao outro.
- Não executados: `.exe` no Windows, máquina.
- Teste mestre (8 G-codes): verde. Nenhum G-code de referência mudou.
- Teste existente alterado, autorizado pelo Igor no cartão de 29/12: `AssistRepete01ViewTests.Segunda_fixacao_nao_repete_e_deixa_fazer_de_novo`. A peça REPETE tem uma janela que a fixação 1 não usina, e desde o PR 408 o Assist a sugere, com razão: o teste agora espera a janela no plano, em vez de plano vazio. Os já usinados passam de 3 para 4, porque os dois furos Ø10 têm fundura diferente e agora são duas regiões.

**Limitações e pendências:**
- Renomear a região não muda o nome das operações que já estão no trabalho. As próximas do Assist saem com o nome novo.
- Renomear não entra no Desfazer. Para voltar ao nome do programa, deixe o campo vazio.
- Dois furos iguais em alturas diferentes são uma região e dois cartões ("1 de 2"): a broca de cada um desce a partir de outro lugar.
- Furação de lado no 4º eixo não é conferida como "já usinado": aparece "Confira".
- Girar a peça não refaz a altura do bruto (já era assim). Ao deitar, digite a altura.
- A leitura antiga de bolsão por face (`FacePocket.cs`), que só os testes usam, continua no código.
- A recusa da Ø10 em canto R5 (N4) continua aberta.

**Como validar no `.exe`:** só com a F3, em `tests/pecas-teste/F3/`. Copiar `F3.step` e `F3.casillas-ferramentas` para uma pasta. O Assist procura em todos os bancos da fresa, então a ferramenta e o número citado no "Por quê" podem ser de outro banco.
1. CAM → Ferramentas → Importar banco → `F3.casillas-ferramentas`. Trabalho fresa novo → abrir `F3.step`. Bruto 144 × 94 × 30, com 2 mm em volta. Na árvore, abrir "Peça". Esperado: "Regiões a usinar 14", de "Degrau 1" a "Furo Ø24".
2. Clicar em "Bolsão 2" na árvore. Esperado: o fundo dele laranja no 3D, e o painel com "Bolsão 2 · 30 × 22, 10 mm de fundo" e "Abre por cima, fechado em volta".
3. Clicar em "Janela" e olhar a peça por baixo no 3D. Esperado: abertura de um lado ao outro, com os quatro cantos R5.
4. Assist → "Peça STEP do Trabalho", Alumínio 6061, Sugerir plano. Esperado: os mesmos nomes da árvore, cada cartão com "Abre…", Renomear e "Por quê".
5. No cartão do "Bolsão 2", Renomear para "Alojamento". Esperado: o cartão e a operação mudam de nome; no CAM, a árvore também. Tentar "Bolsão 1": recusa, porque já existe.
6. Revisar, digitar o que falta (saída da broca 0,5) e aplicar. Escolher o zero, conferir o G54 e apertar **Gerar**. Esperado: nenhum aviso grave. Enviar ao Code e simular: nenhum rápido no material.
7. Salvar, fechar e abrir. Esperado: "Alojamento" na árvore e no Assist.
8. "+ Fixação", virar 180° e confirmar a posição. Sugerir de novo. Esperado: "Rebaixo Ø16 nº 1" no plano; furos passantes, janela e contorno como já usinados; e a lista "Regiões que não abrem por cima nesta posição", com o que a fixação 1 fez, o furo Ø6 de lado e os dois furos inclinados que faltam.
9. Aplicar, escolher o zero e o G55 da fixação 2 e apertar **Gerar**. Esperado: um programa com M00 e nenhum aviso grave.

**Referência de tela aprovada pelo Igor:** `docs/mockups/PECA-EXATA-01B-1-sugerir.png`, `-2-virada.png` e `-3-cam.png` (29/12).
