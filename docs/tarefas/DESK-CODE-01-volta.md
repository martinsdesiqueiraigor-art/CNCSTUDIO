## DESK-CODE-01: relatório

**Feito:**
- S1: ferramentas e zeros só no Setup. A Configuração da máquina ficou com limites, ponto decimal, rápido e rotação máxima, mais o aviso com os botões que abrem o Setup. Zeros G54–G59 no passo 03 Posição.
- S2: Estatísticas com Operação e Código (mesma fonte do web) e, no torno, "Geometria" (descrição da ferramenta; Ø só em broca e macho).
- S3: HD na fresa usa grade 800 só no gráfico do Code (CAM continua em 400); meia seção desligada por padrão.
- S4: `Mcs01Tests` independe da quebra de linha.

**Arquivos:** `Dialogs/MachineSettingsDialog.*`, `Setup/` (`SetupPanel.cs`, `ToolsStep.cs`, novo `OffsetsBlock.cs`), `MainWindow.axaml(.cs)`, `MainWindow.Setup.cs`, `MainWindow.Ribbon.cs`, `Views/StatisticsPanel.axaml.cs`, `Graphics/` (`GraphicsPanel.*`, `GraphicsView.cs`), `Settings/AppSettings.cs` (só comentário), `tests/…/DeskCode01Tests.cs` (novo), `tests/…/Mcs01Tests.cs`.

**Testes:**
- Aprovados: suíte do Core no Windows, 2.869 aprovados e 2 ignorados (2.871), com os 3 de `DeskCode01Tests`. App compila sem erro.
- Reprovados: nenhum no final. Antes da S4, só `Mcs01Tests.AfterACycleTheMoveModeAndFeedComeBack` (CRLF).
- Não executados: `Mcs01Tests` no Linux; tempo da F1 com e sem HD (Igor dispensou); o 3D (HD e meia seção) no `.exe`; roteiros F1 e T1.
- Na S3 a suíte não rodou separada: a fatia só mexe no App, e a suíte final cobre o ramo inteiro.
- Teste mestre (8 G-codes): verde.
- Testes alterados: `Mcs01Tests.AfterACycleTheMoveModeAndFeedComeBack`, autorizado na ficha (S4). O que ele confere não mudou.

**Conferido em foto sem tela (1280×720, PROGRAMAT1.nc, perfil falso com cópia do config):** Configuração com o aviso, Setup › Posição com os zeros, Estatísticas do torno (T5 "Broca Ø6", T6 "Broca Ø12").

**Limitações e pendências:**
- Medidas antigas: a tela antiga já gravava no setup do programa, então não há migração a fazer.
- O campo "Ø só para desenhar ferramenta sem medida" saiu (decisão do Igor). O valor gravado continua valendo (padrão 10), sem tela para mudar.
- Zeros G54–G59 continuam valendo para todos os programas; por programa exigiria mudar o formato do setup.
- HD na fresa: valor 800 escolhido pelo Igor (o web no PC usa 400); custo não medido.
- Estatísticas ficaram mais largas: em 1280 as últimas colunas pedem rolagem e a nota acima da tabela aparece cortada à direita até rolar.
- A leitura de um config antigo com zeros não tem teste automático (o campo não mudou; os testes do Core não alcançam o App).

**Como validar:**
1. Abrir `PROGRAMAT1.nc`; Config. › Configuração da máquina: só limites e programa, com o aviso no topo.
2. Setup ▾ › Setup de Usinagem: 03 Posição mostra G54–G59; 04 Ferramentas mostra T5 e T6 como Broca Ø6 e Ø12.
3. Estatísticas (torno): colunas Operação, Código e Geometria.
4. Peça F1: ligar e desligar o HD e comparar a parede e o fundo do bolsão; ver se a simulação não trava.
5. Torno, vista Frente: peça inteira (meia seção desligada).
