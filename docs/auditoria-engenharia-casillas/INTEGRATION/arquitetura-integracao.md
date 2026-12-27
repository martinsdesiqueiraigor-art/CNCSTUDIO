# Arquitetura da integração

Commit auditado: 0d5765b

## Dependências

```mermaid
flowchart TD
  App["CncStudio.App (computador)"] --> Core["CncStudio.Core"]
  App --> Step["CncStudio.Step"]
  Web["CncStudio.Web (navegador)"] --> Core
  Step --> Core
  Step --> OCC["OpenCASCADE"]
```

CAM, Code e Assist não são projetos separados: são pastas do Core e telas do App. O Core não conhece a tela.

## Quem liga as telas

`src/CncStudio.App/MainWindow.Modules.cs` atribui funções às telas. Não há injeção de dependência nem barramento de eventos.

| Ligação | Sentido | O que leva | Linha |
|---|---|---|---|
| `Cam.OpenWithPackage` | CAM > Code | Texto, nome e `CamHandoff` | `:60` |
| `Cam.OpenInEditor` | CAM > Code | Só texto e nome | `:54` |
| `Cam.SaveProgram` | CAM > disco | Programa e pacote ao lado | `:66-96` |
| `Assist.PlanDrawing`, `PlanStepDrawing` | CAM > Assist | Contornos ou leitura do STEP | `:238`, `:240` |
| `Assist.PlanStock`, `PlanFixture` | CAM > Assist | Bruto e fixação | `:247`, `:246` |
| `Assist.PlanMaxRpm` | Configuração > Assist | Limite do fuso do perfil ativo, para fresa e torno | `:250` |
| `Assist.PlanCabinet` | Bancos > Assist | Ferramentas de todos os bancos da fresa | `:252` |
| `Assist.SavePartBank` | Assist > bancos | Banco da peça, que fica ativo | `:256-268` |
| `Assist.ApplyPlan`, `ApplyStepPlan` | Assist > CAM | Operações | `:241`, `:269` |
| `Assist.ApplyLathePlan` | Assist > CAM torno | Operações, em troca das atuais | `:277` |
| `Assist.ProgramSource` | Code > Assist | Tempo e trocas | `:290` |
| `Cam.JobProgramChanged` | CAM > Assist | Aviso de programa refeito (único evento direto entre os dois) | `:294` |

## Interfaces do Core entre módulos

| Classe | Papel | Arquivo |
|---|---|---|
| `CamHandoff` | Monta o pacote do CAM | `src/CncStudio.Core/Cam/CamHandoff.cs:220`, `:239` |
| `CamHandoffJson` | Lê e grava o pacote | `src/CncStudio.Core/Cam/CamHandoffJson.cs` |
| `CamHandoffProgram` | Escreve e lê os dados em comentários do G-code | `src/CncStudio.Core/Cam/CamHandoffProgram.cs:157` |
| `CamHandoffCode` | Decide qual dado vale no Code e quais avisos mostrar | `src/CncStudio.Core/Cam/CamHandoffCode.cs` |
| `SetupBinding` | Escolhe bruto e ferramenta para a simulação | `src/CncStudio.Core/Setup/SetupBinding.cs` |
| `SimulationFactory` | Monta o simulador, igual para CAM e Code | `src/CncStudio.Core/Simulation/SimulationFactory.cs` |
| `ProgramAnalyzer` | Interpreta o G-code, igual para CAM e Code | Core |

O CAM confere o próprio programa relendo o G-code gerado com o analisador do Code (`src/CncStudio.Core/Cam/CamJobValidation.Simulation.cs:16-36`). É um bom desenho: testa a saída e não a intenção. O custo é que um erro do simulador aparece nos dois lados.

## Quem vale quando há conflito

| Dado | Ordem |
|---|---|
| Bruto no Code | Setup do programa; comentário no G-code; pacote do CAM; automático (`CamHandoffCode.cs:96`) |
| Ø da ferramenta | Setup; pacote do CAM; tabela geral; comentário; padrão (`CamHandoffCode.cs:210-222`) |
| Envio novo pelo botão | Bruto e fixação do CAM passam por cima do setup salvo com o mesmo nome (`src/CncStudio.App/MainWindow.CamHandoff.cs:39-44`) |

Provas: `CamHandoffCodeTests.Comentario_BRUTO_vence_o_do_CAM_e_avisa_se_diferente` e `Desk01HandoffTests.EnvioNovoDoCamValePorCimaDoSetupSalvoComOMesmoNome`.

## Pontos fracos

- As ligações são funções opcionais. Sem uma delas, a função some sem erro.
- Estado global: banco ativo e perfil ativo valem para vários trabalhos ao mesmo tempo.
- Aplicar um plano muda o banco ativo da fresa, o que também afeta a comparação de ferramentas no Code.

## Ideia para o TO-BE

- Um objeto único de projeto, com peça, bruto, fixação, máquina, ferramentas e operações, lido pelos três módulos.
- Perfil de máquina guardado no trabalho, e não como escolha global.

## Questões pendentes

- Comportamento com dois trabalhos abertos e bancos diferentes: não testado.
