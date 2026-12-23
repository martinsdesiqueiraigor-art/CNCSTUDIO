## CAM-TORNO-PADRAO-01: relatório
**Feito:**
- S1: o Core guarda grupos e a cor de cada operação também no trabalho do torno, com as mesmas regras e as mesmas chaves do arquivo da fresa (só quando existem). O sangramento continua por último: a mudança que passaria dele não acontece e o motivo aparece nos avisos. A peça é simulada operação por operação e a trajetória é separada em corte, entrada e rápido.
- S2: o Perfil (2D) pinta o que a operação escolhida cortou, na cor dela, e mostra só a trajetória dela: corte azul, entrada verde e rápido amarelo tracejado. As outras operações não aparecem mais apagadas ao fundo.
- S3: o 3D mostra a peça depois da operação escolhida, com a superfície dela pintada e só a trajetória dela. A peça abre com um quarto aberto ("Em corte") para ver o furo; também há "Peça inteira" e "Transparente".
- Pedidos do Igor de 23/12, iguais aos da fresa: cor forte e opaca, dez cores, "Pintar: Superfície / Volume" e "Só a operação escolhida / Todas as operações". Os botões Pintar, Trajetória e Rápidos valem no Perfil e no 3D; a escolha fica nas preferências do app.
- S4: a árvore é a mesma da fresa: caixa, olho, grupos, tempo, avisos, setas, arrastar, Desfazer e faixa final. A aba Sequência mostra a mesma ordem.

**Arquivos:** Core: `LatheStockTimeline.cs` e `LatheViewOptions.cs` (novos), `LatheJob.cs`, `LatheJobJson.cs`, `CamOperationGroups.cs`, `CamJob.cs` e `CamJobJson.cs` (os grupos passam a servir fresa e torno), `TurningStock.cs`, `CamJobScene.cs`, `LatheSolidRenderer.Simplified.cs`. App: `LatheJobView.Tree.cs`, `LatheJobView.View.cs` e `LatheViewBar.cs` (novos), `LatheJobView.axaml(.cs)`, `.Geometry.cs`, `.Props.cs`, `.Sequence.cs`, `LatheProfileView.cs`, `JobSceneView.cs`, `MillJobSceneView.cs`, `CamView.axaml.cs`, `CamColors.cs`, `AppSettings.cs`, `MainWindow.Modules.cs`.

**Testes:**
- Aprovados: suíte do Core completa, 3343 (2 pulados, que já eram). Novos em `LatheTreeTests` (10): grupos no arquivo, mover com sangramento, cor, trajetória separada, região pintada, cena 3D e preferências.
- Reprovados: nenhum.
- Não executados: `CncStudio.Step.Tests` (o projeto Step não mudou).
- Teste mestre (8 G-codes): verde. `T1.nc` sai igual, com e sem grupos.
- Testes alterados: nenhum.
- App no Linux, T1 em 1280×720, com mouse e teclado simulados: escolher o desbaste interno pinta só o furo no 2D e no 3D; o olho não muda o programa; desmarcar a caixa tira a rosca do programa e marcar devolve igual; criar grupo, arrastar, setas, duplicar e Desfazer fazem o esperado; a T1 em grupos salva, abre e gera o mesmo programa.

**Limitações e pendências:**
- Não conferido: o .exe do Windows e a placa de vídeo real.
- Fora da lista da ficha: `LatheSolidRenderer.Simplified.cs`, que o Code também usa. Depois do faceamento, um disco tampava a boca do furo no 3D e receberia a cor errada. Agora o anel vai do furo ao contorno. O corte da simulação e os avisos não mudam.
- Furação: a descida inteira é entrada (verde), como na fresa. Nas outras operações a entrada termina onde a ferramenta encosta no material, medida pela simulação.
- Decisões minhas, fáceis de mudar: o grupo novo nasce antes do sangramento; o sangramento pode entrar num grupo, desde que continue por último; a linha apagada "Fixação 2 · em breve" saiu, como na fresa.
- O 3D mostra a peça depois da operação escolhida, não a peça final. Com "Todas as operações", mostra a final.
- Avisos fixos do canal de face e do sangramento ("rode a primeira vez no ar") contam na faixa final enquanto a operação for assim: a T1 mostra 3.
- Simulação é verificação, nunca garantia.

**Como validar:** abrir `tests/pecas-teste/T1/T1.casillas-job` no CAM.
1. Escolher "8 · INTERNO D18": o furo fica pintado no Perfil e no 3D, só com a trajetória dela.
2. Em "Pintar", trocar para Volume e para Todas as operações.
3. Criar um grupo e arrastar operações pelos pontinhos para dentro dele.
4. Escolher a última operação antes do sangramento e apertar a seta para baixo: ela não passa, e o motivo aparece.
5. Desmarcar a caixa da rosca: ela sai do programa. Acender o olho de outra operação: o programa não muda.
6. Salvar, abrir de novo e conferir os grupos e a aba Sequência.
