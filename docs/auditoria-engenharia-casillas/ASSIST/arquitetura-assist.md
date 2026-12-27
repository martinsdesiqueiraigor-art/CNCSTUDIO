# Arquitetura do Assist

Commit auditado: 0d5765b

## Visão geral

```mermaid
flowchart LR
  subgraph Tela["Tela (CncStudio.App)"]
    AV["AssistView: Preparar, Sugerir, Revisar, Orçar, Bibliotecas"]
    MW["MainWindow.Modules: ligações"]
    CV["CamView e JobView"]
  end
  subgraph Core["Regras (CncStudio.Core)"]
    SP["StepPlanSource"]
    CA["ContourAudit"]
    PL["AssistPlanner"]
    PR["PlanReview"]
    LP["LathePlanShapes e LathePlanner"]
    LIB["AssistLibrary"]
    CB["CamJobBuilder"]
  end
  CV -->|"contornos, malha, bruto"| MW --> AV
  AV --> SP --> PL
  AV --> CA --> PL
  LIB --> PL
  PL -->|"PlanResult"| PR -->|"CamOperationSpec"| AV
  PL -->|"testa se gera"| CB
  LP -->|"testa se gera"| CB
  AV -->|"aplicar"| MW --> CV
```

As regras ficam no Core e não dependem da tela. A tela só junta dados, mostra e chama as regras.

## Componentes

| Componente | Papel | Arquivo |
|---|---|---|
| `StepPlanSource.FromMesh` | Tira contornos, furos e bolsões da malha | `src/CncStudio.Core/Assist/StepPlanSource.cs:37` |
| `ContourAudit.Check` | Recusa desenho aberto, cruzado ou ambíguo | `src/CncStudio.Core/Assist/ContourAudit.cs` |
| `AssistPlanner` | Escolhe estratégia, ferramenta, ordem e parâmetros da fresa | `src/CncStudio.Core/Assist/Planner.cs:143` |
| `PlanPocket` | Compara desbaste adaptativo com uma ou duas fresas | `src/CncStudio.Core/Assist/PlanPocket.cs:84-131` |
| `PlanMagazine` | Sugere e confere a posição T | `src/CncStudio.Core/Assist/PlanMagazine.cs` |
| `PlanReview.Review` | Só libera operações com campos confirmados | `src/CncStudio.Core/Assist/PlanReview.cs:208` |
| `PlanValidity.CheckApply` | Recusa plano desatualizado | `src/CncStudio.Core/Assist/PlanStamp.cs:179` |
| `ViseCheck.Run` | Confere medidas da morsa | `src/CncStudio.Core/Assist/ViseCheck.cs` |
| `LathePlanShapes.Read`, `LathePlanner.Plan` | Lê o perfil e planeja o torno | `src/CncStudio.Core/Assist/LathePlanShape.cs:52`; `LathePlanner.cs:76` |
| `PartBank` | Junta os bancos da fresa e cria o da peça | `src/CncStudio.Core/Assist/PartBank.cs:26`, `:68` |
| `AssistLibrary` | Materiais, morsas e castanhas | `src/CncStudio.Core/Assist/AssistLibrary.cs` |
| `Quote`, `QuoteProgram` | Tempo e orçamento | `src/CncStudio.Core/Assist/Quote.cs`, `QuoteProgram.cs` |

## Dados

| Dado | Conteúdo | Onde vive |
|---|---|---|
| `PlanInput` | Contornos, espessura, material, ferramentas, profundidades, limite do fuso | Memória |
| `PlanResult` | Operações, notas, o que ficou fora, registro dos dados de origem | Memória; some depois de aplicar |
| `PlanReviewResult` | Operações confirmadas ou um motivo de recusa | Memória |
| `CamOperationSpec` | Operação do CAM, o mesmo tipo usado pela tela do CAM | Trabalho (`.casillas-job`) |
| Biblioteca | JSON `casillas-assist-biblioteca`, versão 1 | Configurações do programa (`src/CncStudio.Core/Assist/AssistLibraryJson.cs`) |

O Assist não tem formato próprio de peça nem de operação: usa os tipos do CAM. Esse é o ponto mais forte da integração.

## Como o plano corre

```mermaid
sequenceDiagram
  participant U as "Usuário"
  participant A as "AssistView"
  participant P as "AssistPlanner"
  participant R as "PlanReview"
  participant C as "CAM"
  U->>A: "Sugerir"
  A->>P: "PlanInput (em segundo plano)"
  P-->>A: "PlanResult"
  U->>A: "digita T, alturas, profundidades e fixação"
  A->>R: "Review"
  R-->>A: "operações ou motivo"
  A->>A: "grava o banco da peça"
  A->>C: "fixação, material, espessura e operações"
```

O cálculo corre fora da tela (`src/CncStudio.App/Modules/AssistView.Plan.cs:762`). Antes de aplicar, o plano é conferido de novo e o banco da peça é gravado primeiro; se a gravação falhar, nada muda no trabalho (`AssistView.Plan.cs:129-184`).

## Limites da arquitetura

- As ligações entre telas são funções atribuídas à mão em um só lugar (`src/CncStudio.App/MainWindow.Modules.cs:238-294`). Uma ligação esquecida vale nulo e a função some sem erro.
- Aplicar não é uma transação: banco, fixação, bruto e operações entram em passos seguidos.
- O reconhecimento do Assist é separado do reconhecimento do CAM (achado C8).

## Ideia para o TO-BE

- Um só reconhecedor de geometria para Assist e CAM.
- Aplicar o plano em um passo único, que possa ser desfeito.

## Questões pendentes

- Se o desfazer do CAM volta todo o efeito do Aplicar, incluindo banco e fixação: não testado.
