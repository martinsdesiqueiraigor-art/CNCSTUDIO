# Ficha DESK-CODE-01: uma tela só de setup, estatísticas e acabamento do 3D no Code desktop
Tamanho: G (mexe no config.json de ferramentas e na grade da simulação da fresa) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 6b58660 (já com o DESK-3D-01, PR 320) · Ramo: ajuste-DESK-CODE-01 · Pasta: C:\Projetos\_worktrees\DESK-CODE-01
Objetivo: o Setup de Usinagem passa a ser a única tela de setup do programa (a Configuração da máquina deixa de repetir ferramentas e zeros), e corrigir o resto que a verificação do .exe do dev achou (build 605, PROGRAMAT1.nc, 20/12), fechando as pendências do DESK-3D-01. Pedido do Igor 20/12: "o ideal era ficar só a tela de setup".
Ler: @src/CncStudio.App/Dialogs/MachineSettingsDialog.axaml.cs, @src/CncStudio.App/Views/StatisticsPanel.axaml.cs, @src/CncStudio.App/Settings/AppSettings.cs (Setups, Tools, WorkOffsets, WithToolKinds)
Pode mexer: src/CncStudio.App/Dialogs/MachineSettingsDialog.*, a tela do Setup de Usinagem (só para receber o que sai da Configuração), os menus Setup ▾ e Config. (`MainWindow.axaml`, `MainWindow.Ribbon.cs`), src/CncStudio.App/Views/StatisticsPanel.*, src/CncStudio.App/MainWindow.axaml.cs (só `EffectiveDiameter` e a ligação das estatísticas), src/CncStudio.App/Graphics/ (HD da fresa, padrão da meia seção), src/CncStudio.App/Settings/AppSettings.cs, testes novos `DeskCode01Tests`
Não pode mexer: o web, o formato do setup (`SetupJson`) e o do config.json (campos antigos continuam sendo lidos), `SimulationFactory.DesktopCells` usado pelo CAM, os 8 G-codes, arquivos protegidos
Testes autorizados a mudar: `Mcs01Tests` (só na S4): deixar o texto dos programas de teste independente da quebra de linha. Motivo: `AfterACycleTheMoveModeAndFeedComeBack` procura `":F0.2\n"` e falha no Windows com CRLF (`core.autocrlf=true`); no Linux passa. O que o teste confere não muda.

Pronto quando (o Igor no .exe):
1. Ferramentas e zeros do programa só se editam no Setup de Usinagem. A Configuração da máquina fica só com o que é da máquina (limites de curso, ponto decimal, rápido, rotação máxima) e tem um aviso "Ferramentas e zeros ficam no Setup" que abre o Setup no passo certo.
2. Um programa que já tinha medidas gravadas pela tela antiga ("Medida deste programa") abre e simula igual: as brocas T5 (Ø6) e T6 (Ø12) do PROGRAMAT1.nc aparecem como "Broca" com o diâmetro.
3. Nas Estatísticas do torno, a coluna Ø mostra valores que fazem sentido (diâmetro da broca; nas ferramentas de torno, vazio ou o raio da ponta com nome certo), e cada ferramenta mostra a operação e o código, como no web.
4. Com "HD" ligado, a parede e o fundo de um bolsão da peça F1 ficam visivelmente menos serrilhados que sem HD, sem travar a simulação.
5. A suíte do Core passa inteira no PC do Igor (Windows), sem a falha do `Mcs01Tests`.

## O que a verificação achou (build 605, 20/12)
| # | Onde | O que acontece | Onde está no código |
|---|---|---|---|
| A0 | Config. da máquina × Setup de Usinagem | duas telas editam as ferramentas (e os zeros) do mesmo programa, e mostram coisas diferentes | `MachineSettingsDialog` (abas Ferramentas e Zeros) × Setup de Usinagem (passos Posição e Ferramentas) |
| A1 | Config. → Ferramentas (torno) | a lista de tipos não tem "Broca" nem "Macho"; as brocas viram "Desbaste externo, raio 0". No Setup de Usinagem as mesmas aparecem certas, como "Broca Ø6" | `MachineSettingsDialog.LatheKinds` |
| A2 | Estatísticas (torno) | coluna "Ø (mm)": T1 = 20, T7 (barra interna) = 0,1, T8 (bedame) = 0,1 | `StatisticsPanel` col. 2, `DiameterOf = EffectiveDiameter` |
| A3 | Estatísticas | sem a operação e o código de cada ferramenta (o web tem) | `StatisticsPanel` × web `StatsPanel.cs` |
| A4 | 3D, opção HD | na fresa, o HD não muda a grade (fixa em 400) | `GraphicsPanel` → `SimulationFactory.MillStock(..., DesktopCells)` |
| A5 | 3D, vista Frente | "Meia seção" ligada por padrão mostra o corte bege em cima; no web a Frente mostra a peça inteira | `GraphicsPanel.axaml` `SectionCheck IsChecked="True"` |
| A6 | Suíte do Core no Windows | 1 falha (CRLF) | `Mcs01Tests.cs:474` |

## Fatias
- **S0 Plano (Plan Mode, parar para o OK do Igor):** mapear onde cada dado da Configuração da máquina é gravado (`Tools`, `WorkOffsets`, `Setups`, bancos) e quem lê, e propor para onde vai cada campo. Mostrar ao Igor uma imagem de referência das duas telas depois da mudança (regra: mudança de tela começa por imagem aprovada).
- **S1 Uma tela só (A0, A1):**
  - A aba Ferramentas sai da Configuração da máquina. O que ela gravava continua sendo lido: as medidas antigas entram no setup do programa na primeira abertura, sem perder nada e sem inventar valor (campo vazio fica vazio).
  - Zeros G54–G59: vão para o passo Posição do Setup (decisão do Igor).
  - No lugar, um aviso com botão que abre o Setup de Usinagem no passo Ferramentas.
  - O problema da broca (A1) some junto, porque o Setup já tem "Broca".
  - Testes novos: um config.json antigo com medidas de ferramenta abre e a simulação usa as mesmas medidas; ida e volta das ferramentas de torno pelo setup.
- **S2 Estatísticas (A2, A3):** a coluna Ø só mostra diâmetro em broca, macho e fresa. Nas ferramentas de torno, mostra a descrição da ferramenta (ex.: "Desbaste externo DCMT11T308 R0,8", a mesma do Setup), nunca um número inventado. Colunas Operação e Código, com os dados que o web já usa (mesma fonte do Core). Testes novos do texto das colunas.
- **S3 3D (A4, A5):** HD na fresa com uma grade maior só no gráfico do Code (o CAM fica com `DesktopCells`), no mesmo valor do web. Medir o tempo da peça F1 com e sem HD, e se ficar lento demais, parar e avisar. Meia seção desligada por padrão, como no web (decisão do Igor). Teste da peça F1 no fim.
- **S4 Teste no Windows (A6):** só no `Mcs01Tests`, normalizar a quebra de linha dos programas de teste antes do `Replace`. Rodar a classe no Windows e no Linux.
- **S5 Volta:** suíte do Core uma vez e o teste mestre, Volta e PR rascunho.

Decisões já tomadas:
- A tela que vale é a do Setup de Usinagem; a Configuração da máquina fica só com o que é da máquina.
- Nada se perde: config.json e programas antigos abrem e simulam igual.
- A grade do CAM não muda.

Decisões do Igor (20/12):
- Zeros G54–G59 vão para o passo Posição do Setup de Usinagem.
- Estatísticas, ferramenta de torno: no lugar do Ø, a descrição da ferramenta.
- Meia seção desligada por padrão.

## Riscos e o que não dá para testar aqui
- O 3D só aparece no .exe do Windows: a S3 é conferida pelo Igor, ou por mim no PC dele, com a peça F1.
- Grade maior na fresa pode pesar em PC fraco: a S3 mede o tempo e, se passar do razoável, vira decisão do Igor.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) e T1 (torno) no fim.
- Uma rodada só de teste no .exe, no fim, com poucos prints.
- Volta em `docs/tarefas/DESK-CODE-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes. Copiar esta ficha para `docs/tarefas/DESK-CODE-01.md` no ramo da tarefa.
