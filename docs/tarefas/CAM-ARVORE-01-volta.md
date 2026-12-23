## CAM-ARVORE-01: relatório
**Feito:**
- S1: o Core guarda grupos e a cor de cada operação, no trabalho e no arquivo. Os grupos só vão para o arquivo quando existem, e trabalho sem grupos abre como antes, com as operações soltas. O Desfazer devolve operações, grupos e olhos juntos.
- S2: no alto, nome do trabalho, tempo total, máquina e material ("não definido"); logo abaixo, peça e ferramentas. Bruto e origem ficam dentro da Fixação 1, e clicar neles abre o cartão na Preparação. A coluna abre com 340 px (arrasta de 200 a 420).
- S3: cada operação tem alça, caixa, olho, ícone na cor dela, nome, ferramenta, tempo e selo. A escolhida abre e mostra geometria, trajetória, bruto e o texto dos avisos.
- S4: grupos com caixa de três estados, olho, quantidade, tempo somado e nome (duplo clique, F2 ou painel direito). Recolher e expandir todos no alto.
- S5: setas e arrastar, inclusive de um grupo para outro; botões só com ícone e dica; faixa do pé amarela com avisos e verde sem.
- Pedido pelo Igor (23/12): dez cores, as do exemplo dele. A primeira operação de cada tipo leva a cor do tipo (faceamento verde, bolsão azul, contorno ciano, furação âmbar, macho vermelho, 3D roxo, chanfro amarelo, gravação lima); as repetidas levam cores livres. A peça no 3D ficou em #8E99A8.
- Pedido pelo Igor (23/12): no botão "Pintar" do 3D, "Só a operação escolhida" ou "Todas as operações". Com todas, cada superfície fica na cor da última operação que cortou ali. Vale em Superfície e em Volume. A escolha fica nas preferências do app.

**Arquivos:** Core: `CamOperationGroups.cs` (novo: grupos, mudança de lugar, cor e Desfazer), `CamJob.cs`, `CamJobJson.cs`, `CamStockTimeline.Removed.cs`, `CamViewOptions.cs`. App: `CamTree.cs`, `CamOpRow.cs`, `CamGroupRow.cs`, `CamTreeDrag.cs` (novos, sem nada próprio da fresa, para o torno usar), `JobView.Tree.cs` (novo, com a árvore que estava em `JobView.axaml.cs`), `JobView.axaml`, `JobView.Props.cs`, `JobView.Stock.cs`, `JobView.Part3D.cs`, `MillJobSceneView.cs`, `CamShell.cs`, `CamColors.cs`, `UiKit.cs`.

**Testes:**
- Aprovados: suíte do Core completa, 3331 (2 pulados, que já eram), antes das cores e do "pintar todas"; depois deles, os testes da área (a suíte completa fica com a Prévia). 27 casos novos, em `CamOperationGroupsTests` e `CamRemovedSurfaceTests`.
- Reprovados: nenhum.
- Não executados: `CncStudio.Step.Tests` (o projeto Step não mudou).
- Teste mestre (8 G-codes): verde.
- Testes alterados: nenhum.
- App no Linux, F1 em 1280×720, com mouse e teclado simulados: criar três grupos deixa o programa idêntico; arrastar, setas, duplicar, remover e a caixa do grupo fazem o esperado; Desfazer devolve o programa idêntico; salvar e ler de novo dá o mesmo arquivo; abrir um trabalho antigo não o marca como alterado.

**Limitações e pendências:**
- Não conferido: o .exe do Windows, a placa de vídeo real e a flange.
- Decisões minhas, fáceis de mudar: na alça, soltar na metade de baixo da linha põe a operação depois dela; soltar abaixo de tudo deixa solta no fim; no limite sem grupo ao lado, a seta tira a operação do grupo; com o grupo escolhido, as setas movem o grupo inteiro e a lixeira desfaz só o grupo (as operações ficam).
- Operação nova entra solta no fim da lista, como antes.
- "Excesso" no meio do programa é esperado e não conta como aviso. Avisos do tipo "confira na simulação" contam enquanto a operação for assim: a F1 mostra 14.
- A barra de baixo continua dizendo "Pronto para gerar" quando só há avisos, porque eles não travam o programa.
- São 10 cores: a partir da décima primeira operação elas se repetem.
- O azul do corte tem menos contraste sobre o bolsão, que agora também é azul.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` no CAM.
1. Clicar em "Novo grupo" (pasta com +), dar o nome e apertar Enter.
2. Arrastar "4 · BOLSAO ADAPTATIVO" pelos pontinhos até o título do grupo.
3. Com ele escolhido, usar as setas: no limite, ele passa de grupo ou fica solto.
4. Desmarcar a caixa do grupo: as operações dele saem do programa. Desfazer devolve.
5. Escolher uma operação com "!": o texto do aviso aparece dentro dela.
6. Salvar, abrir de novo e conferir os grupos.
