## CAM-VISTA3D-01: relatório
**Feito:**
- S1: o Core separa a trajetória do programa por operação e em corte, entrada (rampa, hélice, mergulho, furação) e rápido tracejado. No 3D da superfície e no texto em cilindro, só a primeira descida depois de um rápido é entrada.
- S2: a vista 3D mostra só a trajetória da operação escolhida (corte azul, entrada verde, rápido amarelo tracejado, com legenda) e pinta a face dela na cor da operação, inclusive no bolsão automático. Operação que veio do desenho acende o contorno que usa.
- S3: a caixa põe e tira a operação do programa; o olho só mantém a trajetória visível junto com a escolhida (vale também na vista 2D).
- Ajuste pedido pelo Igor (23/12): a operação escolhida pinta a região de onde tirou material (fundo e paredes), opaca e na cor cheia, por cima do bruto e da peça transparentes. Vale também para operação que veio do desenho 2D. Escolher a linha "Geometria" pinta só a face ou a aresta dela. As cores de operação agora são 5 (lilás, rosa, laranja, vermelho e magenta), longe do azul da trajetória.
- Pedido pelo Igor (23/12, "Pode"): botão "Pintar: Superfície / Volume" no 3D. Abre em Superfície; em Volume, a operação pinta translúcido o material que tirou. A escolha fica nas preferências do app, não no trabalho.
- S4: botão "Desenho 2D", desligado ao abrir. Sem peça STEP, o desenho continua visível, porque ele é a peça.

**Arquivos:** Core: `CamOperationPaths.cs` e `CamStockTimeline.Removed.cs` (novos), `VoxelStock.cs` (ler um estado guardado), `CamJobScene.cs`, `CamViewOptions.cs`, `SceneRole.cs`, `ScenePalette.cs`, `SimulationScene.cs` (só o papel novo na lista dos que giram com a mesa). App: `MillJobSceneView.cs`, `JobView.axaml.cs`, `JobView.Geometry.cs`, `JobView.Part3D.cs`, `JobView.Stock.cs`, `CamShell.cs`, `CamColors.cs`, `CamOpTimes.cs`, `GlSceneView.cs` (visibilidade da entrada, que fica por cima do rápido na furação).

**Testes:**
- Aprovados: suíte do Core, 3300 (2 pulados, que já eram), antes do ajuste das cores e da região; depois dele, os testes da área (a suíte completa fica com a Prévia). 13 testes novos, em `CamOperationPathsTests` e `CamRemovedSurfaceTests`.
- Reprovados: nenhum.
- Não executados: `CncStudio.Step.Tests` (o projeto Step não mudou).
- Teste mestre (8 G-codes): verde.
- Testes alterados: nenhum.
- App no Linux, F1 em 1280×720 com 3D por software: clicar no olho de outra operação deixa o programa idêntico; desmarcar a caixa do bolsão tira a operação do programa; Desfazer devolve o programa idêntico; "Desenho 2D" começa desligado.

**Limitações e pendências:**
- Não conferido: o .exe do Windows, a placa de vídeo real, a flange e um trabalho só com DXF na tela (este tem teste no Core).
- A cor da operação ainda segue a posição na lista. A cor fixa por operação é da CAM-ARVORE-01.
- Na coluna de 240 px, a caixa encurta os nomes e os selos de bruto encostam no olho, que continua clicável. A CAM-ARVORE-01 alarga a coluna e refaz a linha.
- A região sai do cálculo "Bruto por operação", na resolução da grade. Com ele desligado, calculando ou sem estado, a operação pinta a geometria (face, aresta ou contorno), como antes.
- Operação que veio do desenho não tem linha "Geometria" na árvore.
- O olho não é gravado no arquivo.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` no CAM.
1. Ligar o 3D: a peça aparece sem os contornos brancos.
2. Clicar em "4 · BOLSAO ADAPTATIVO": a região que ele cortou fica pintada e só a trajetória dele aparece.
3. Clicar no olho de "7 · DESBASTE 3D CALOTA": a trajetória dela se soma e o programa não muda.
4. Desmarcar a caixa do bolsão: ele sai do programa. Desfazer devolve.
5. Em "Pintar", escolher Volume: o material tirado aparece translúcido.
6. Ligar "Desenho 2D": os contornos aparecem sobre a peça.
