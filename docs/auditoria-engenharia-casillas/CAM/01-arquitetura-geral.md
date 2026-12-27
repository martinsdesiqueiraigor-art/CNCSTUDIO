# CAM 01: Arquitetura geral do ecossistema

Commit auditado: 0d5765b

Este documento mostra como os projetos se encaixam. O detalhe de cada assunto tem dono: estratégias e geometria em [02](02-catalogo-estrategias.md), [03](03-motor-geometrico.md), [04](04-fundamentos-matematicos.md) e [09](09-encadeamento-validacao.md); estoque em [05](05-estoque-evolutivo.md), simulação em [06](06-simulacao-virtual.md) e gráfico em [07](07-motor-grafico.md); Code em [CODE](../CODE/README.md); Assist em [ASSIST](../ASSIST/README.md); troca de dados em [INTEGRATION](../INTEGRATION/README.md). Bibliotecas em [08](08-core-bibliotecas-dependencias.md). Testes em [10](10-testes-desempenho.md).

## 1. Resumo

- Os três módulos (CAM, Code e Assist) são **telas do mesmo executável**, sobre uma única biblioteca de lógica, a `CncStudio.Core`. Não são três programas nem três serviços.
- O Core não tem pacote NuGet e não conhece a tela (`src/CncStudio.Core/CncStudio.Core.csproj:3-12`; nenhum `using Avalonia` no projeto).
- A tela do desktop é **code-behind**, em classes `partial` grandes. Não há MVVM, `ViewModel`, `INotifyPropertyChanged`, `DataContext` nem injeção de dependência (busca em `src/`: zero ocorrências).
- A ligação entre módulos é feita por **delegates** (`Func`/`Action`) preenchidos em um só lugar: `MainWindow.InitModules` (`src/CncStudio.App/MainWindow.Modules.cs:21`).
- A versão web tem Code, geradores, Otimizador, Academy e um CAM rápido. **Não tem Assist** (`src/CncStudio.Web/wwwroot/platform-ui.js`, item `assist` com `desktop: true`) nem STEP.

## 2. Projetos e referências

| Projeto | Papel | Referencia | Na `.sln`? | No CI? |
|---|---|---|---|---|
| `src/CncStudio.Core` | Toda a lógica: dialetos, executor, CAM, Assist, estoque, cena, pós | nada | sim | sim |
| `src/CncStudio.Step` | Lê STEP pelo OpenCASCADE e entrega `TriangleMesh` | Core | não (entra pela referência do App) | só compila |
| `src/CncStudio.App` | Desktop Avalonia (`CasillasCode.exe`) | Core, Step | sim | compila e publica |
| `src/CncStudio.Web` | WebAssembly (Avalonia.Browser + HTML/JS) | Core | não | compila e publica |
| `tests/CncStudio.Core.Tests` | xUnit do Core | Core | sim | **roda** |
| `tests/CncStudio.Step.Tests` | xUnit da leitura STEP | Step | não | não roda |
| `tests/CncStudio.App.Tests` | Tela em janela real do Windows | App | não | não roda |
| `tools/CncStudio.Screenshots` | Fotos da tela sem monitor | App | não | só no `ci.yml`, sem barrar |
| `firmware/dnc-caixa` | Firmware C++ da caixa DNC (ESP32-P4) | nada do .NET | não | não |

Evidência: `CncStudio.sln` (três projetos), cada `.csproj`, `.github/workflows/ci.yml:32-59` e `previa.yml:23-26`.

Além das referências, há **código compartilhado por link de arquivo**, que não aparece no grafo de projetos:

| Arquivo | Mora em | Também compila em | Evidência |
|---|---|---|---|
| `CycleDrawing.cs`, `StockDimensions.cs`, `BrazilianCulture.cs` | Web | App | `CncStudio.App.csproj:59-65` |
| `GCodeColorizer.cs`, `LineMotionRenderer.cs`, `ProblemMarks.cs`, `ToolMarksStrip.cs` | App | Web | `CncStudio.Web.csproj:36-42` |

Ou seja, App e Web dependem um do outro pelos arquivos, nos dois sentidos. Funciona, mas é acoplamento escondido.

## 3. Mapa geral

```mermaid
flowchart TB
  subgraph DESK["Desktop: CasillasCode.exe (CncStudio.App)"]
    MW["MainWindow (abas, análise, configurações)"]
    CODE["Code: editor + GraphicsPanel"]
    CAM["CAM: CamView, JobView (fresa), LatheJobView (torno), ModelView"]
    AST["Assist: AssistView"]
    OUT["Otimizador, Macro, DNC, Configuração"]
    LIC["Conta: LicenseGate, AccountService"]
  end
  subgraph WEB["Web: CncStudio.Web (WebAssembly)"]
    MV["MainView + BackplotView"]
    JS["wwwroot: scene3d.js, web.js, account.js"]
  end
  STEP["CncStudio.Step (StepMeshReader)"]
  OCCT["OpenCASCADE nativo (OcctNet.Wrapper)"]
  subgraph CORE["CncStudio.Core (sem NuGet, sem tela)"]
    CJ["Cam + Cam3D: CamJobBuilder, LatheJobBuilder, CamPost"]
    AS["Assist: AssistPlanner, LathePlanner"]
    AN["ProgramAnalyzer: Parser, MachineExecutor"]
    SIM["Simulation: HeightMap, VoxelStock, TurningStock"]
    SC["Scene + Rendering"]
  end
  SRV["Servidor de contas (Supabase)"]
  MW --> CODE
  MW --> CAM
  MW --> AST
  MW --> OUT
  MW --> LIC
  LIC --> SRV
  JS --> SRV
  AST -- "operações e contornos por delegate" --> CAM
  CAM -- "programa + pacote CamHandoff" --> CODE
  CAM --> CJ
  AST --> AS
  AS --> CJ
  CODE --> AN
  CODE --> SIM
  CODE --> SC
  CJ -- "simula cada operação" --> AN
  CJ --> SIM
  AN --> SIM
  CAM --> STEP
  STEP --> OCCT
  STEP --> CJ
  MV --> AN
  MV --> SIM
  MV --> JS
```

## 4. Camadas dentro do Core

Contagem de linhas em `.cs`, sem contar os testes (medida nesta auditoria).

| Pasta (namespace) | Arquivos | Linhas | Responsabilidade |
|---|---|---|---|
| `Cam` | 91 | 28.276 | Trabalho de fresa e torno, operações 2,5D, pós, banco de ferramentas, bruto por operação, validação |
| `Cam3D` | 26 | 7.064 | Malha, STL, reconhecimento de faces e furos, desbaste, acabamento e resto 3D |
| `Execution` | 16 | 6.032 | Interpretador do G-code (Fanuc e Siemens, fresa e torno) |
| `Scene` | 20 | 4.708 | Descrição da cena 3D (malhas, linhas, câmera) sem biblioteca gráfica |
| `Simulation` | 17 | 4.052 | Remoção de material |
| `Assist` | 17 | 3.841 | Planejadores, bibliotecas, morsa, orçamento |
| `Editing` | 10 | 2.971 | Ferramentas de texto, ajuda, ciclos |
| `Setup` | 8 | 1.941 | Bruto, fixação e ferramentas do programa |
| `Academy` | 11 | 1.766 | Lições e corretor |
| `Generators` | 14 | 1.655 | Macros e geradores |
| `Optimizer` | 12 | 1.650 | Compactação de programa (independente do resto) |
| `Dialects` | 3 | 1.601 | Dialeto e tradução MCS |
| `Rendering` | 7 | 1.464 | Desenho 3D por software |
| Demais (Trajectory, Reports, Lexing, Dnc, Parsing, Account, Statistics, Diagnostics, Panel, Preferences, Geometry e raiz) | 39 | 4.424 | Apoio |
| **Total** | **291** | **71.445** | |

A direção esperada seria texto → execução → simulação → cena → CAM → Assist. Na prática **há ciclos entre pastas** (conferidos pelos `using`):

| Ciclo | Evidência |
|---|---|
| `Cam` ↔ `Cam3D` | 12 arquivos de `Cam` usam `Cam3D`; 15 de `Cam3D` usam `Cam` |
| `Cam` ↔ `Setup` | 7 e 2 arquivos |
| `Cam` ↔ `Scene` | 6 e 1 arquivos |
| `Simulation` ↔ `Scene` | 4 e 5 arquivos |
| `Simulation` ↔ `Setup` | 3 e 2 arquivos |
| `Execution` ↔ `Trajectory` | 8 e 2 arquivos |

Como tudo é um assembly só, o compilador aceita. A consequência é que não dá para separar o CAM, a simulação ou o Assist em bibliotecas sem antes quebrar esses ciclos.

`Generators`, `Optimizer`, `Dnc`, `Account` e `Preferences` não têm `using` de outras pastas do Core: já são módulos soltos.

## 5. Como cada módulo se apoia no Core

| Módulo | Entrada na tela | Entrada no Core | Saída |
|---|---|---|---|
| Code | `MainWindow.StartAnalysis` (`MainWindow.axaml.cs:682`) | `ProgramAnalyzer.Analyze` (`ProgramAnalyzer.cs:59`): `GCodeParser.Parse` → `MachineExecutor.Execute` → avisos → estatísticas | `ProgramAnalysis` |
| Code, sólido | `GraphicsPanel.Rebuild` (`Graphics/GraphicsPanel.axaml.cs:371`) | `MaterialSimulator`, `VoxelSimulator` ou `TurningSimulator` | cena e colisões |
| CAM fresa | `JobView` | `CamJobBuilder.Build` (`Cam/CamJob.cs:454`) → `CamPost.Generate` | `JobBuild` (programa, erros, avisos) |
| CAM torno | `LatheJobView` (`LatheJobView.axaml.cs:644`) | `LatheJobBuilder.Build` | `LatheBuild` |
| Assist fresa | `AssistView.Plan.cs:762` | `AssistPlanner.Plan` | operações do próprio CAM |
| Assist torno | `AssistView.Lathe.cs:125` | `LathePlanner.Plan` | operações do torno |

Três fatos importantes:

1. **O CAM se confere com o interpretador do Code.** `CamStockTimeline` analisa o G-code gerado com `ProgramAnalyzer` (`Cam/CamStockTimeline.cs:329`), e `CamJobValidation.Simulation.cs:20` também. É um bom desenho: erro do pós tende a aparecer na simulação. O limite: um erro de leitura do executor vale para os dois lados e não aparece.
2. **O Assist gera no formato do CAM.** `PlanPocket.RestResult` chama `CamJobBuilder.Build` (`Assist/PlanPocket.cs:146`). Não há um segundo motor de percurso.
3. **Se uma operação falha, não sai programa.** `CamJobBuilder.Assemble` devolve texto vazio com os erros (`Cam/CamJob.cs`, método `Assemble`).

## 6. Padrões usados

| Padrão | Onde | Observação |
|---|---|---|
| Code-behind com `partial` | `JobView`, `MainWindow`, `LatheJobView`, `AssistView`, `MainView` | A tela guarda o estado e chama o Core direto |
| Registros imutáveis e funções estáticas | `CamOperationSpec`, `CamOperations`, `CamJobBuilder` | Fácil de testar; é o que permite a suíte grande do Core |
| Fábrica | `SimulationFactory` | Usada pela web, pelo CAM e pelo Validar. **O desktop Code monta à mão** (item 9) |
| Interface para trocar o motor | `IMaterialSimulation`, `IMaterialMesh`, `ITipCutter`, `ILoopField` | Só sete interfaces no Core |
| Delegates no lugar de DI | `MainWindow.Modules.cs:42-345` | Um lugar só para ver as ligações, mas sem contrato nomeado |
| Rascunho e OK | `CamOperationDraft` + `JobView.Draft.cs` | Campo só vale depois do OK |
| Desfazer por cópia | `CamJobUndo` (`JobView.axaml.cs:31`, `LatheJobView.axaml.cs:21`) | |
| Memória de resultado | `Surface3DMemory` (`Cam/Surface3DMemory.cs:16`): `ConditionalWeakTable` por malha, até 32 percursos | Comparação exata das entradas, sem tolerância |
| Carimbo de dados | `DataStamp` | Marca resultado do Assist como desatualizado |

### Threads

- A análise do Code espera 500 ms sem digitação, roda em `Task.Run`, cancela a anterior e confere um número de versão antes de aplicar (`MainWindow.axaml.cs:72`, `682-727`).
- Bruto por operação, resto 3D, STEP, STL e avisos do CAM também rodam em `Task.Run` com cancelamento (`JobView.Stock.cs:129`, `JobView.Resto.cs:98`, `JobView.Part3D.cs:182`).
- Na **web tudo roda na thread da página**: `MainView.Analyze` chama o analisador direto (`MainView.axaml.cs:1667`). A simulação é fatiada por `SimulationDriver`, com 12 ms por fatia (`Simulation/SimulationDriver.cs:12`). A análise não é fatiada: programa muito grande trava a página enquanto calcula.

## 7. Estado e persistência

| Dado | Onde fica | Formato | Gravação segura? |
|---|---|---|---|
| Programa | arquivo do usuário | texto | não: `File.WriteAllTextAsync` direto (`MainWindow.axaml.cs:297`) |
| Trabalho CAM | `.casillas-job` | JSON versionado (`CamJobJson`, `LatheJobJson`) | não: abre e sobrescreve (`CamView.axaml.cs:419`) |
| Pacote CAM → Code | `PECA.nc.casillas-cam` | JSON com hash do programa (`CamHandoff`) | não (`CamHandoffCode.cs:381`) |
| Banco de ferramentas | `%APPDATA%\CncStudio\ferramentas\*.casillas-ferramentas` | JSON | **sim**: `.tmp` e troca (`ToolBankStore.cs:69-70`) |
| Configuração, zeros G54 a G59, setups dos programas, perfis de máquina, biblioteca do Assist | `%APPDATA%\CncStudio\config.json` | JSON único (`AppSettings`) | **não** (`AppSettings.cs:396`) |
| Sessão da conta | `%LOCALAPPDATA%\CncStudio\conta` | cifrado no Windows (DPAPI) | sim (`SessionVault.cs:160`) |
| Web | `localStorage` e IndexedDB `casillas-code` (`web.js:265-307`) | JSON e texto | do navegador |

**Risco confirmado na leitura:** `AppSettings.Load` trata qualquer erro de leitura como "começar do zero" e não avisa (`AppSettings.cs:368-388`). Ao fechar a janela, `OnWindowClosing` grava sempre (`MainWindow.axaml.cs:535`). Um `config.json` truncado, por exemplo por queda de energia durante a gravação, vira perda definitiva de zeros, setups, perfis de máquina e biblioteca do Assist. Não há cópia de segurança do arquivo ruim. Além disso, perfil de máquina inválido é removido em silêncio (`AppSettings.cs`, `Normalize`, `MachineProfiles.RemoveAll`).

Não há salvamento automático do trabalho do CAM. Ao sair, o programa pergunta pelos não salvos (`MainWindow.axaml.cs:549`).

## 8. Conta e licença (só o papel na arquitetura)

- `LicenseEvaluator` (Core) é uma função pura: recebe a última resposta do servidor e a hora, devolve a situação (`Account/LicenseEvaluator.cs:65`). Tem teste próprio (`LicenseEvaluatorTests`).
- `LicenseGate` (App) é o ponto único de bloqueio, chamado em 25 lugares da tela. Sem licença o app abre e mostra, mas não simula, salva nem gera.
- O **Core não confere licença**. A trava é da tela. `SetToolPath` e `Refresh` do gráfico a consultam para decidir se a simulação corre (`GraphicsPanel.axaml.cs:344` e `351`).
- `AccountService` e a tela de conta não têm teste automático.

## 9. Pontos de acoplamento e classes grandes

| Classe | Arquivos | Linhas somadas | Comentário |
|---|---|---|---|
| `JobView` (App) | 21 | 9.501 | Tela da fresa: árvore, painel, bruto, STEP, 3D, resto, avisos |
| `MainView` (Web) | 16 | 6.800 | Tela web inteira |
| `LatheJobView` (App) | 11 | 4.532 | Tela do torno |
| `MainWindow` (App) | 18 | 4.473 | Janela, abas, módulos, configuração |
| `MachineExecutor` (Core) | 5 | 4.120 | Interpretador; fresa, torno, macro e ciclos na mesma classe |
| `CamOperations` (Core) | 4 | 3.008 | Estratégias 2,5D |
| `AssistView` (App) | 8 | 2.894 | Tela do Assist |

Soma dos arquivos que declaram a classe; alguns têm outros tipos junto.

| Ponto | Por que pesa | Evidência |
|---|---|---|
| **Desktop não usa `SimulationFactory.Create`** | `GraphicsPanel.Rebuild` repete a montagem da simulação. A regra do bruto redondo já é diferente: a fábrica confere a origem do bruto, o painel não. Correção em um lado pode não chegar ao outro | `GraphicsPanel.axaml.cs:371-420` × `SimulationFactory.cs:144-187` |
| **Web e desktop tratam o 4º eixo de forma diferente** | A web lê a linha `4O EIXO` do programa ou supõe o centro, com aviso. O desktop só usa o perfil de máquina ativo. Sem perfil, o corte com a peça girada **é pulado** | `MainView.axaml.cs:1665-1671` × `MainWindow.axaml.cs:679-680`, `SimulationFactory.cs:87-92` |
| `InitModules` | Um método liga dezenas de delegates entre CAM, Assist, Code e configuração | `MainWindow.Modules.cs:21` |
| `AppSettings` | Preferência de tela, dados técnicos e histórico no mesmo objeto; salvo por inteiro a cada mudança (39 chamadas de `_settings.Save()`) | `Settings/AppSettings.cs:96` |
| Testes de tela por reflexão | `RealWindow` lê campos privados pelo nome; renomear um campo quebra o teste em execução, não na compilação | `tests/CncStudio.App.Tests/RealWindow.cs:34-43` |

### Prova do 4º eixo sem perfil

Programa: bruto 100 × 60 × 40, T1 Ø10, `G0 A90.`, `G0 Z-10.`, `G1 X40.`. Análise com as configurações padrão, sem `PartFrame`, que é o que o desktop passa sem perfil ativo.

| Caso | Material removido (soma de alturas) | Rápidos no material acusados |
|---|---|---|
| Sem giro | 35.160 | 1 |
| Com `A90.` | **0** | **0** |

O aviso mostrado no caso girado diz que o corte "é simulado em voxels" (`Execution/MachineExecutor.cs:600`). Neste caso isso não é verdade: `voxels=False`. Prova em `provas/D/rotary/Program.cs`. O simulador em si está em [06](06-simulacao-virtual.md) e em [CODE](../CODE/simulacao-cnc.md).

## 10. Situação das partes

| Parte | Classificação | Base |
|---|---|---|
| Core como biblioteca única para desktop e web | Validada | 3.573 testes passaram nesta execução |
| Leitura STEP → malha | Validada (no Linux) | `StepMeshReaderTests`, 9 de 9 |
| Telas do desktop | Não validada | 8 testes só rodam no Windows; aqui não rodaram |
| Telas da web | Não validada | sem teste |
| Persistência do banco de ferramentas | Validada | `ToolBankTests` |
| Persistência do `config.json` | Não validada | sem teste; risco descrito no item 7 |
| Conta no servidor | Não validada | fora do escopo; só a regra local tem teste |

## 11. Divergências entre documentação e código

- `CLAUDE.md` não cita `tests/CncStudio.App.Tests` na tabela de projetos; ele existe.
- `PlatformModules.cs:22` descreve o CAM como "2,5D". O código também tem desbaste, acabamento e resto 3D (`JobOpKind`, `Cam/CamJob.cs:6`).

## 12. Ideias para o TO-BE

1. Fazer o `GraphicsPanel` usar `SimulationFactory.Create`, como web e CAM já fazem.
2. Colocar a regra do giro (perfil, linha do programa, suposto) no Core, igual para desktop e web.
3. Gravar `config.json` com arquivo temporário e troca; ao falhar a leitura, guardar o arquivo ruim e avisar.
4. Separar dados técnicos (zeros, perfis, setups) das preferências de tela.
5. Quebrar os ciclos `Cam` ↔ `Cam3D` e `Simulation` ↔ `Scene` antes de dividir o Core.
6. Mover os sete arquivos ligados por link para um projeto comum de tela.

## Questões pendentes

- Comportamento real no Windows (OpenGL, janela, serial): não verificável neste ambiente.
- A versão web não foi compilada nesta auditoria (precisa do workload `wasm-tools`, ausente). A leitura cobre só o código.
- Quanto tempo a análise trava a página web com programa grande: não medido.
