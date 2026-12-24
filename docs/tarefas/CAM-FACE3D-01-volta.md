## CAM-FACE3D-01: relatório
**Feito:**
- Fatia 1: o Acabamento 3D corta só onde a esférica encosta nas faces escolhidas, até a borda delas. A altura vem da peça inteira, então as faces vizinhas não são invadidas.
- Fatia 2: superfície curva e chanfro, na peça ou na árvore, oferecem "Acabamento 3D"; com Ctrl, várias faces viram uma operação só. A sobra desta operação é contada nas faces escolhidas.
- Fatia 3: "Onde cortar" no lugar de "Limite de área" no acabamento: peça inteira, faces escolhidas ou um contorno. Trocar seleção, + Adicionar e ✕.
- Fatia 4: conferência e este relatório.

**Arquivos:**
- Core: `SurfaceFinish.cs`, `DropCutter.cs`, `Surface3D.cs`, `JobFromGeometry.cs`, `FaceMenu.cs`, `CamLeftover.cs`.
- Core, fora da lista da ficha: `PartGeometryList.cs` (diz se a face é curva) e `CamWarnings.cs` (a linha "Faces escolhidas" entra como lembrete).
- App: `JobView.LimitPick.cs`, `JobView.PartTree.cs`, `JobView.Part3D.cs`, `JobView.Geometry.cs`.
- Testes: `CamFace3D01Tests.cs` (novo).

**Testes:**
- Aprovados: suíte inteira do Core, 3464 (uma vez, no fim); 2 pulados, os mesmos de antes
- Reprovados: nenhum
- Não executados: `CncStudio.Step.Tests` (o STEP não foi mexido) e o .exe do Windows
- Teste mestre (8 G-codes): verde, sem programa de referência alterado
- Testes existentes alterados: nenhum

**Medido na F2 (simulação; Esférica Ø6; sobra na superfície da calota acima de 0,1 mm):**

| Onde cortar | Passo 0,2: corte / sobra | Passo 1,5: corte / sobra |
| --- | --- | --- |
| Só a calota (novo) | 405 s / 0,2 mm³ | 77 s / 12,5 mm³ |
| Círculo Ø40 (como está na F2) | 395 s / 8,0 mm³ | 52 s / 99,5 mm³ |
| Peça inteira | 2852 s / 8,0 mm³ | não medido agora |

- Corte além da peça: 0 em todos.
- No chanfro de fora, passo 0,2: 410 s de corte, 841 descidas e 49 m de rápido.

**Conferido na tela (Linux, 1280×720, armário da F1):**
- F2: clique na calota abre o menu "Superfície curva" com Acabamento 3D, sem Chanfro. Pelo painel da escolha, a operação nasce com a face, o Z do fundo −10 e os campos vazios pendentes.
- F2, op. 3: trocar o Círculo Ø40 por "Faces escolhidas", somar o fundo e tirar no ✕ volta ao mesmo programa.
- "Faces escolhidas" sem nada escolhido na peça: a lista volta e a mensagem diz o que fazer.
- Salvar e abrir de novo mantém a face.
- F2 e F1 com a calota escolhida: o Validar não acusa nada grave, nem corte além da peça nem rápido no material.

**Limitações e pendências:**
- O canto entre a calota e o fundo continua com sobra: a esférica não chega nele (etapa 8).
- Parede em pé, furo e face virada para baixo são recusados, com o motivo.
- Faces longas e finas têm muitas subidas.
- Num chanfro a ponta da esférica desce além da borda; a operação avisa até que Z.
- Com passo grande, o corte leva mais tempo que com o limite: há linhas a mais junto da borda, para a sobra ali não ser maior que no meio.
- A mensagem de operação criada aparece com a marca "Erro" na lista de avisos. Já era assim nas outras operações; não mexi.
- Falta conferir no .exe do Windows.

**Como validar:** abrir `tests/pecas-teste/F2/F2.casillas-job` com o armário da F1.
1. Clicar na calota e em "Acabamento 3D": nasce uma operação com a face escolhida e os campos vazios pendentes.
2. Escolher a Esférica Ø6, passo 0,2 e tolerância 0,002, completar o que faltar e OK: o percurso cobre só a calota.
3. Validar: sem corte além da peça nem rápido no material nessa operação.
4. Ctrl + clique no fundo do Ø40, "+ Adicionar" e OK; depois ✕ no fundo e OK: o tempo volta ao de antes.
5. Salvar, abrir de novo e conferir a face em "Onde cortar".
