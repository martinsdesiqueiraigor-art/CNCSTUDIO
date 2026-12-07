## SIM-INICIO-01: relatório
**Feito:**
- Torno começava com a ferramenta no zero da peça (X0 Z0 = centro da face, dentro da barra) e o primeiro G00 era desenhado saindo de lá. Opção nova `MachineSettings.StartUnknown` (desligada por padrão): o primeiro movimento reto começa no próprio destino, então a ferramenta aparece no primeiro ponto programado (EXEMPLO_TORNO: X52 Z2; T1: X80 Z50). O Code web liga a opção. Mesma quantidade de movimentos e mesmas linhas; arco como primeiro movimento não muda.
- A simulação "reiniciava sozinha" porque, ao abrir o Code com o 3D ligado (e a cada nova análise: setup, comando), o 3D recriado cortava a peça do zero na frente da pessoa até chegar ao passo atual. Agora a cena nova só aparece quando já está no passo atual (o rodapé mostra "3D nn%" enquanto prepara).
- O passo atual é guardado no aparelho e volta ao reabrir o Code (pausado). Trocar 2D/3D não volta mais ao passo 0. Mudar setup ou comando (Fanuc/Siemens) mantém o passo. Abrir outro programa continua começando no início.

**Arquivos:** src/CncStudio.Core/Execution/MachineSettings.cs, src/CncStudio.Core/Execution/MachineExecutor.cs, src/CncStudio.Web/MainView.axaml.cs, src/CncStudio.Web/MainView.Sim3D.cs, src/CncStudio.Web/MainView.Setup.cs, tests/CncStudio.Core.Tests/StartUnknownTests.cs

**Testes:**
- Aprovados: suíte do Core inteira, 2.414 (2 ignorados, como antes), com os 8 G-codes de referência.
- Reprovados: nenhum.
- Testes alterados: nenhum. Novos (6): torno começa no primeiro ponto, sem a opção continua do zero, mesmas linhas e destinos, simulador do torno começa no primeiro ponto, fresa não traça do zero, arco como primeiro movimento não muda.
- Observação: a primeira tentativa (mudar para todos, desktop incluso) quebrava 13 testes antigos (tempo de rápido, chanfro de canto no 1º movimento, ponto de partida). Por isso virou opção só do Code web.

**Conferido na nuvem:** web publicada e aberta no Chromium 1280×720, "Usar sem conta", REBAIXO_CANAL: início com a ferramenta em X52 Z2 fora da barra (2D e 3D); barra no passo 33, 3D → 2D → 3D continua no 33; recarregar a página volta no passo 33 com a peça parada (quadros de 1 em 1 s iguais).

**Limitações e pendências:**
- O desktop continua saindo do zero da peça (não mudei, para não mexer em teste existente). Se quiser igual, é uma ficha pequena ligando a opção no desktop.
- Na fresa, eixo que o primeiro bloco não diz (ex.: Z num "G00 X Y") continua valendo 0 até o programa dizer.
- Não rodei play até o fim (pede conta).

**Como validar:**
1. Prévia, Code, abrir EXEMPLO_TORNO ou T1, ir ao início (⏮): a ferramenta está fora da barra, no primeiro ponto do programa.
2. Ligar o 3D, avançar até o meio, fechar a aba e abrir de novo: volta no mesmo passo, sem cortar nada sozinho.
3. Trocar para 2D e voltar para 3D: continua no mesmo passo.
4. Abrir o Setup, salvar: continua no mesmo passo, pausado.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DwtMa1FgmmupVtdNPU
