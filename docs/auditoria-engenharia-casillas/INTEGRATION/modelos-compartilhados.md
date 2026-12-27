# Modelos compartilhados e duplicados

Commit auditado: 0d5765b

## Modelos usados por mais de um módulo

| Modelo | Quem usa | Arquivo |
|---|---|---|
| `Contour`, `Point2`, `Segment2` | CAM e Assist | `src/CncStudio.Core/Cam/Contour.cs`, `Geometry2D.cs` |
| `TriangleMesh`, `MeshFeatures` | CAM e Assist | `src/CncStudio.Core/Cam3D` |
| `CamOperationSpec`, `CamTool`, `CamLevels` | CAM e Assist | `src/CncStudio.Core/Cam/CamJob.cs:92`; `ToolPath.cs:26` |
| `BankTool`, `ToolBank` | CAM e Assist; o Code consulta | `src/CncStudio.Core/Cam/ToolBank.cs:176`, `:247` |
| `MachineProfile` | CAM e Assist | `src/CncStudio.Core/Cam/MachineProfile.cs:79` |
| `CamHandoff` | CAM e Code | `src/CncStudio.Core/Cam/CamHandoff.cs:168` |
| `ToolPath` e `Move` (do G-code) | Code e conferências do CAM | `src/CncStudio.Core/Trajectory/Move.cs:29` |

## Formatos de arquivo

| Formato | Conteúdo | Versão | Se for mais novo ou inválido |
|---|---|---|---|
| `.casillas-job` (fresa) | `CamJob`: contornos, operações, bruto, zero, fixação, caminho do STEP | 1 a 10; grava a menor que serve | Versão maior que 10 é recusada; campo opcional estragado é ignorado com aviso |
| Trabalho de torno, formato `casillas-job-torno` | `LatheJob` | 1 | Versão maior é recusada |
| `.casillas-cam` | `CamHandoff` | 1 | Ignorado com aviso |
| `.casillas-ferramentas` | `ToolBank` | 1 | Mais novo abre só para leitura |
| Setup do Code | `MachiningSetup` | 2, com migração da 1 | Usa o padrão, com aviso |
| `casillas-assist-biblioteca` | Materiais, morsas, castanhas | 1 | Ver `src/CncStudio.Core/Assist/AssistLibraryJson.cs` |

Evidência: `src/CncStudio.Core/Cam/CamJobJson.cs:47-57` e `:650`; `LatheJobJson.cs:18` e `:390`; `CamHandoffJson.cs:15-19`; `ToolBankJson.cs:22-26`; `src/CncStudio.Core/Setup/SetupJson.cs:18-48`.

Pontos importantes:

- O trabalho **não guarda a malha** do STEP, só o caminho, os giros e um resumo da caixa. Se o arquivo sumir, os contornos continuam, mas não dá para clicar em faces (`src/CncStudio.App/Modules/JobView.Part3D.cs`, `PartStepCard`).
- Os bancos ficam em arquivos próprios, fora do trabalho (`src/CncStudio.Core/Cam/ToolBankStore.cs`). A operação leva uma cópia dos dados de corte e o número F.
- O programa e o pacote são dois arquivos. Mover só um deixa o Code no caminho dos comentários.

## Duplicações

| Conceito | Modelos | Conversão | Risco |
|---|---|---|---|
| Bruto | `JobStock`, `JobStockShape` e `StockSolid` (CAM); `HandoffStock` (pacote); `SetupStock` (Code); `Stock` (simulador); comentário no G-code | `ToSetupStock`, `SetupBinding.ToStock`, `StockNote` | Cada formato novo precisa entrar em todos. Bruto em STEP para no pacote |
| Ferramenta | `BankTool`, `CamTool`, `LatheTool`, `HandoffTool`, `SetupTool` (Setup), `ToolProfile` | `FromBank`, `FromHeader`, `ProfileOf`, `ToProfile` | Suporte e corte útil somem no meio; tipos especiais viram topo reto |
| Nome `SetupTool` | Duas classes: `src/CncStudio.Core/Reports/SetupSheet.cs:22` e `src/CncStudio.Core/Setup/MachiningSetup.cs:403` | Nenhuma | Confusão na manutenção |
| Fixação | `JobFixture` (texto), `ViseEntry` e castanhas (Assist), `LatheFixation`, `HandoffLatheGrip`, `SetupFixture` (Code) | Texto na fresa; parcial no torno | As medidas da morsa não chegam ao Code |
| Material | `MaterialEntry` (Assist), `CamJob.Material` (texto), `SetupStock.Material` (texto) | Só o nome, do Assist ao CAM | Três fontes que podem divergir. O setup nasce com "Aço" (`MachiningSetup.cs:143`) |
| Movimento | `ToolMove` (CAM) e `Move` (Code) | Pelo G-code | Aceitável: a releitura testa a saída |
| Furo reconhecido | `StepPlanSource`, `HoleRecognizer`, `CamJobFromGeometry` | Nenhuma | Respostas diferentes para a mesma peça (C7, C8) |
| Bolsão reconhecido | `StepPlanSource`, `CamJobFromGeometry.AddPocket`; `FacePocket` e `CamJobPart.AddPocket` só em testes | Nenhuma | Código antigo mantido por testes |
| Conferência da fixação | `ViseCheck` (Assist) e `SetupReview` (Code) | Nenhuma | Critérios separados |
| Zero da peça | `JobZero` (CAM), `HandoffZero`, tabela G54 a G59 do Code | Pacote | O Code avisa se a tabela tiver valor (`CamHandoffCodeTests.Tabela_de_zeros_com_valor_so_avisa`) |

## Valores supostos no caminho

O CAM segue a regra "nada suposto": campo vazio fica ausente. O setup do Code não segue: `SetupStock`, `SetupFixture` e `SetupTool` nascem com medidas prontas (`src/CncStudio.Core/Setup/MachiningSetup.cs:138-143`, `:305-309`, `:418-467`). Quando a conversão não preenche um campo, vale o número de fábrica.

## Ideia para o TO-BE

- Um modelo de bruto, um de ferramenta e um de fixação, com campos opcionais, usados pelos três módulos.
- Medidas da morsa no trabalho e no pacote.
- Remover o código que só os testes chamam, depois de levar os testes para a rota em uso.

## Questões pendentes

- Quais campos de fábrica do setup aparecem marcados como supostos na tela do Code: ver [CODE](../CODE/README.md).
- Leitura de arquivos `.casillas-job` de versões antigas reais: só os testes do repositório foram considerados.
