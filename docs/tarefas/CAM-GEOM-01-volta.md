## CAM-GEOM-01: relatório
**Feito:**
- Fatia 1: as faces e arestas da peça têm nome, grupo e Z. Corrigido o STEP: paredes e raios do bolsão da F1 saíam como uma face só.
- Fatia 2: árvore e peça ligadas. O mouse acende em branco dos dois lados, o clique escolhe (laranja), Ctrl soma ou tira, Esc limpa. O painel "Geometria" mostra Z, diâmetro e os botões para criar operação.
- Fatia 3: no desbaste e no acabamento 3D, "Escolher na peça" e clique numa aresta fechada, na peça ou na árvore. Fica salvo no trabalho; se a aresta sumir, a operação fica Incompleta.
- Fatia 4: conferência e este relatório.
- O cálculo de trajetória não mudou.

**Arquivos:**
- Core: `PartGeometryList.cs` (novo), `MeshFeatures.cs`, `JobFromGeometry.cs`, `JobGeometry.cs`, `Surface3D.cs` (só o texto do limite) e `WallSection.cs`.
- App: `JobView.PartTree.cs` e `JobView.LimitPick.cs` (novos), `GlSceneView.cs`, `MillJobSceneView.cs`, `CamTree.cs`, `CamColors.cs` e as partes de `JobView`.
- Testes: `CamGeom01Tests.cs` (novo) e um teste a mais em `StepMeshReaderTests.cs`.
- Fora da lista da ficha: `WallSection.cs`. "Contorno por dentro" recusava os furos Ø9 da F1 como contrassaída, por causa de triângulos tortos da malha.

**Testes:**
- Aprovados: suíte inteira do Core, 3429 (uma vez, no fim); 2 pulados que já eram pulados no `dev`
- Reprovados: nenhum
- `CncStudio.Step.Tests`: 9 aprovados, rodados na fatia 1
- Não executados: o .exe do Windows
- Teste mestre (8 G-codes): verde, sem programa de referência alterado
- Testes existentes alterados: nenhum

**Conferido na tela (Linux, 1280×720, mouse e teclado de verdade):**
- F1 em STL: 59 faces e 39 arestas (o STEP dá as mesmas linhas, conferido por teste). Mouse na calota acende "Superfície curva"; clique na peça marca a linha.
- F1, op. 7: aresta Ø40 escolhida na peça e pela árvore; clique numa face diz o motivo e continua esperando; Esc, trocar de operação e Desfazer funcionam. Salvo e aberto de novo, o limite continua.
- F2, op. 2: o limite pela aresta dá o mesmo programa que o "Círculo Ø40" da lista.
- Trabalho só com DXF e T1 (torno): abrem, com a árvore no formato de antes.

**Limitações e pendências:**
- F1, op. 7: com o limite Ø40 a fresa Ø16 não acha o que cortar, e as ops. 7 e 8 param com o motivo escrito. Acontece igual com o círculo da lista, e também com "Centro no limite". Na F2, com a Ø6, funciona. O arquivo da F1 ficou como estava (Peça inteira).
- As faces do STEP e do STL são lidas da malha: as medidas são para conferir no desenho.
- O menu da face ainda chama a calota de "Parede inclinada" e oferece Chanfro. Fica para a etapa 7.
- Grupo com mais de 200 linhas mostra as 200 primeiras; o resto se escolhe clicando na peça.
- Falta conferir no .exe do Windows.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` com o armário da F1, mostrar a peça no 3D.
1. Abrir Peça, Faces, "Superfícies curvas e chanfros" e passar o mouse em "Superfície curva": a calota acende em branco.
2. Clicar num furo Ø9 na peça: a linha dele fica marcada. Esc limpa.
3. Abrir `F2.casillas-job`, op. 2, Estratégia, "Escolher na peça" e clicar na aresta Ø40: o programa continua gerando.
4. Salvar, abrir de novo e mostrar a peça: o limite continua "Círculo Ø40 · Z 0 (da peça)".
5. Trabalho só com DXF e T1: como antes.
