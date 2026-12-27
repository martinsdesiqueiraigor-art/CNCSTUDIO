# Arquitetura do Casillas Code

Commit auditado: 0d5765b

O Code é um só motor, escrito em C# no `src/CncStudio.Core`, com duas telas: desktop (`src/CncStudio.App`) e web (`src/CncStudio.Web`). A visão de todos os projetos e das bibliotecas está em [CAM/01](../CAM/README.md).

## Componentes

| Camada | Pasta ou arquivo | Papel |
|---|---|---|
| Core | `Lexing/GCodeLexer.cs` | Texto em palavras, com linha e coluna |
| Core | `Parsing/GCodeParser.cs` | Palavras em blocos (`NcBlock`) |
| Core | `Dialects/` | Fanuc, Siemens e MCS; `McsTranslator` traduz MCS para ISO, linha a linha |
| Core | `Execution/MachineExecutor*.cs` | Executa os blocos e gera movimentos |
| Core | `Execution/PathPostProcessing.cs` | Cantos e compensação G41/G42 |
| Core | `Trajectory/` | `Move`, `ToolPath`, tempo (`MoveTiming`), clique na trajetória |
| Core | `ProgramAnalyzer.cs` | Junta tudo: `ProgramAnalysis` com trajetória, avisos e estatística |
| Core | `Setup/` | Bruto, fixação e ferramentas; `SetupReview` faz a Conferência |
| Core | `Simulation/` | Remoção de material: mapa de alturas, voxel, torno |
| Core | `Scene/` | Descreve a cena 3D sem depender de placa de vídeo |
| Core | `Rendering/` | Desenho por CPU e malhas |
| App | `Graphics/` | OpenGL, 2D e controle do play |
| Web | `MainView.Sim*.cs`, `Scene3DView.cs`, `wwwroot/scene3d.js` | Laço da tela e three.js |

O Core não tem `PackageReference` no projeto (`src/CncStudio.Core/CncStudio.Core.csproj`).

## Do texto à cena

```mermaid
flowchart TD
    A["Texto do programa"] --> B["GCodeLexer"]
    B --> C["GCodeParser: blocos"]
    M["McsTranslator (só MCS)"] --> B
    A --> M
    C --> D["MachineExecutor: movimentos"]
    D --> E["PathPostProcessing: cantos e G41/G42"]
    E --> F["ToolPath + diagnósticos"]
    F --> G["ProgramAnalyzer: ProgramAnalysis"]
    G --> H["SimulationFactory.Create"]
    S["Setup ou comentário BRUTO"] --> H
    H --> I["MaterialSimulator (mapa de alturas)"]
    H --> J["VoxelSimulator (peça girada)"]
    H --> K["TurningSimulator (torno)"]
    I --> L["SimulationScene: SceneSnapshot"]
    J --> L
    K --> L
    L --> N["GlSceneView (desktop, OpenGL)"]
    L --> O["Scene3DView + scene3d.js (web, three.js)"]
    F --> P["Vista 2D"]
```

1. `ProgramAnalyzer.Analyze` (`src/CncStudio.Core/ProgramAnalyzer.cs:59`) chama o parser, lê o Ø nos comentários, executa e confere limites de curso.
2. `SimulationFactory.Create` (`src/CncStudio.Core/Simulation/SimulationFactory.cs:145`) escolhe o simulador: torno; voxel, se a peça gira ou o bruto redondo está deitado (`UsesVoxels`, `:95`); senão, mapa de alturas.
3. `SimulationScene` monta a fotografia (`SceneSnapshot`) que as duas telas desenham.

A web chama `SimulationFactory.Create` (`src/CncStudio.Web/MainView.Sim3D.cs:460`). O desktop repete a mesma escolha em `GraphicsPanel.Rebuild` (`src/CncStudio.App/Graphics/GraphicsPanel.axaml.cs:371-436`). São dois lugares para manter iguais.

## Desktop x web

| Tema | Desktop | Web |
|---|---|---|
| Interpretador e simuladores | Core | O mesmo Core |
| Configuração | Zeros, rápido, limites, inteiros e subprograma externo (`src/CncStudio.App/Settings/AppSettings.cs:420-434`) | `MachineSettings.Default` (`src/CncStudio.Web/MainView.axaml.cs:1665`) |
| Grade da fresa | 400 células no lado maior; HD 800 (`GraphicsPanel.axaml.cs:355`, `SimulationFactory.cs:17`) | 200 no celular, 320 no celular em HD, 400 no PC (`SimulationFactory.cs:17-32`) |
| Execução | Fila em segundo plano | Fatias por quadro: 12 ms no play (`SimulationDriver.cs`), 30 ms no salto (`MainView.Sim3D.cs:544`) |
| 3D | OpenGL, com volta para CPU | three.js (WebGL) |
| Faixa Conferência do setup | Sim (`src/CncStudio.App/Setup/SetupPanel.cs:358`) | Nenhuma chamada a `SetupReview` na busca |
| Conferências do torno (`TurningChecks`) | Sim | Sim (`MainView.Sim3D.cs:463`) |

## Divergências entre documento e código

- `docs/produtos/code-web.md` diz que o simulador vale igual para web e desktop. O motor é o mesmo, mas a configuração não (achado B16).
- O mesmo documento lista "G00 no material" sem dizer que isso não funciona com a peça girada (B4) nem na primeira descida depois do G28 (B2).

## Ideia para o TO-BE

- Uma única fábrica de simulação para as duas telas.
- Um perfil de máquina comum para web e desktop.

## Questões pendentes

- As telas não foram abertas nesta auditoria. Os testes do App abortaram por falta de tela (`XOpenDisplay failed`, em `App.log`) até o momento deste texto.
