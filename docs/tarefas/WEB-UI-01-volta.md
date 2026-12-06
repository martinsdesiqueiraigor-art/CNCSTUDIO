## WEB-UI-01: relatório
**Feito:**
- Cabeçalho do Code web: "Abrir" com ícone e texto; Balão e Teclado viram botões redondos de 40 px com ícone (o estado ligado continua laranja); a linha de status do gráfico quebra em até 2 linhas.
- Menu ☰ em blocos com título laranja (ARQUIVO, FERRAMENTAS DO PROGRAMA, CONTA), "Exemplos" dentro de Arquivo. Menu Ver em blocos (GRÁFICO, 3D, CÓDIGO, APARÊNCIA) com a opção nova "Quebrar linhas longas" (sem escolha salva: liga só na tela estreita).
- Fresa no 3D: botão de paleta liga/desliga "Cores por ferramenta" (o mesmo modo técnico do menu, sincronizados) e mostra a legenda T1…Tn embaixo do 3D.
- `SceneCamera.Fit` enquadra pelos 8 cantos da caixa projetados na tela (antes era pela esfera); com o celular em pé a peça ocupa a tela.

**Arquivos:** src/CncStudio.Core/Scene/SceneCamera.cs, src/CncStudio.Web/MainView.axaml, MainView.axaml.cs, MainView.Sim3D.cs, MainView.Keyboard.cs, tests/CncStudio.Core.Tests/SimulationSceneTests.cs, docs/tarefas/WEB-UI-01.md

**Testes:**
- Aprovados: CncStudio.Core.Tests completo uma vez, 2.401 aprovados, 2 pulados (já pulados no dev); filtro SimulationSceneTests 34.
- Reprovados: nenhum
- Não executados: suíte completa de novo (fica com a Prévia); Step.Tests (não mexi em Step).
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum. Teste novo: `AjustarOcupaATelaTambemComOCelularEmPe` (proporções 0,46, 1,0 e 1,8; todas as vistas).

**Conferido na nuvem:** web publicada e aberta no Chromium (1280×720 e 412×860), "usar sem conta": menus, quebra de linha no celular, botão de paleta e legenda T1…T6 com a F1. Fotos em /mnt/project-files/testes-nuvem/web-ui-01/ (fora do repositório).

**Limitações e pendências:**
- Não deu para ver o corte colorido até o fim: a simulação pede conta e não usei login nesta rodada. O Igor confere com a conta.
- A legenda fica embaixo do 3D e não no canto: o 3D da web é um elemento do navegador por cima do Avalonia, nada do Avalonia consegue ficar sobre ele.
- Torno: botão e legenda escondidos até SIM-COR-01 (o torno ainda não guarda qual ferramenta cortou).
- O painel em pílula já era o mesmo no 2D e no 3D; não mudou.
- 3D continua voltando ao começo ao trocar de modo, como antes (decisão do Igor).
- `SceneCamera.Fit` está no Core: o "Ajustar" do desktop também passa a enquadrar pelos cantos (fica um pouco mais justo). A decidir se quer conferir no .exe.

**Como validar:** Prévia do PR no celular e no PC.
1. Abrir o Code, carregar a F1 (tests/pecas-teste/F1/F1.nc) e entrar no Gráfico → 3D.
2. Tocar no botão de paleta: a legenda T1…T6 aparece embaixo do 3D; rodar até o fim e ver cada ferramenta numa cor.
3. Tocar em "Ajustar" com o celular em pé: a peça inteira cabe e ocupa a tela.
4. Abrir ☰ e Ver: blocos com título; no celular o código quebra linhas longas (desliga em Ver → Código).
5. Abrir a T1: o botão de paleta não aparece no torno.
