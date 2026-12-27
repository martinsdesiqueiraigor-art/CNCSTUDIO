# Fluxo de dados: da peça ao simulador

Commit auditado: 0d5765b

## Visão completa

```mermaid
flowchart TD
  S["Arquivo STEP"] -->|"StepMeshReader: triângulos"| M["TriangleMesh"]
  M -->|"giros e topo em Z0"| MP["Malha na posição"]
  MP -->|"MeshFeatures"| F["MeshFace: plano, furo, curva"]
  F -->|"StepPlanSource"| D["StepPlanDrawing: contornos e profundidades"]
  X["Arquivo DXF"] -->|"DxfImporter"| C["Contour"]
  D --> P["PlanInput"]
  C --> P
  P -->|"AssistPlanner"| R["PlanResult"]
  R -->|"PlanReview"| O["CamOperationSpec"]
  F -->|"clique na face no CAM"| O
  C -->|"operação criada no CAM"| O
  O -->|"CamJobBuilder"| T["CamOperation: lista de ToolMove"]
  T -->|"desloca para o zero da peça"| T2["Trajetória no zero do programa"]
  T2 -->|"CamPost: Fanuc ou Siemens"| G["Texto do G-code"]
  O -->|"CamHandoff.Create"| H["Pacote: bruto, ferramentas, zero"]
  G -->|"ProgramAnalyzer"| A["ToolPath: lista de Move"]
  H --> SU["MachiningSetup"]
  A --> SIM["MaterialSimulator"]
  SU --> SIM
  SIM --> V["Material restante e avisos"]
```

## Passo a passo

| Passo | De | Para | Tipo | O que acontece |
|---|---|---|---|---|
| 1 | STEP | Malha | `TriangleMesh` | **Perda:** faces e arestas do CAD, tolerâncias, roscas, cores, montagem |
| 2 | Malha | Malha na posição | `TriangleMesh` | Conversão: giros e topo em Z0 |
| 3 | Malha | Faces | `MeshFace` | Conversão com tolerância; superfícies livres não viram operação 2D |
| 4 | Faces | Desenho do plano | `StepPlanDrawing` | **Perda:** altura onde o furo começa (causa do C3) |
| 5 | Desenho | Plano | `PlanResult` | Regras; ver [planejamento](../ASSIST/planejamento-operacoes.md) |
| 6 | Plano | Operações | `CamOperationSpec` | Compartilhado; profundidade vira Z |
| 7 | Operações | Trajetória | `CamOperation`, `ToolMove` | Cálculo; ver [CAM](../CAM/README.md) |
| 8 | Trajetória | Zero do programa | `CamOperation` | Conversão por subtração do zero |
| 9 | Trajetória | G-code | Texto | **Perda:** nome da estratégia, ligação com a peça, tolerâncias |
| 10 | Trabalho | Pacote | `CamHandoff` | Compartilhado em memória ou em arquivo; material não vai |
| 11 | G-code | Movimentos | `ToolPath`, `Move` | O Code relê o texto; não usa a trajetória do CAM |
| 12 | Pacote e comentários | Setup | `MachiningSetup` | Conversão; ver a tabela seguinte |
| 13 | Movimentos e setup | Material | `HeightMap`, voxels ou `TurningStock` | Aproximação; ver [CODE](../CODE/README.md) |

No torno, os passos 1 a 6 trocam a malha por um perfil (`LatheRevolution` ou `LatheContours`) e as operações são `LatheOperationSpec`.

## Os três caminhos até o Code

| Dado | Botão "Enviar ao Code" | Arquivo `.casillas-cam` ao lado | Só o G-code |
|---|---|---|---|
| Programa | Sim | Sim | Sim |
| Bruto e posição | Sim | Sim | Sim, por comentário; cilindro deitado e STEP não |
| Ø, tipo, ponta e raio da ferramenta | Sim | Sim | Sim, por comentário |
| Suporte da fresa | Sim, se cadastrado | Sim | Não |
| Rotação e avanços como dado | Sim | Sim | Não; só no texto do programa |
| Zero e fixação | Sim | Sim | Não |
| Perfil da máquina | Só o nome | Só o nome | Não |
| Material | Não | Não | Não |

Evidência: `src/CncStudio.Core/Cam/CamHandoff.cs`; `src/CncStudio.Core/Cam/CamHandoffProgram.cs:157`; `CamHandoffTests.Material_nao_vai_e_dados_da_ferramenta_que_o_CAM_nao_tem_ficam_nulos`; `Desk01HandoffTests.CilindroDeitadoEStepNaoViramComentario`.

O pacote leva a marca SHA-256 do programa. Se o texto for editado, o Code avisa (`CamHandoffCodeTests.Programa_editado_ou_renumerado_avisa_e_o_aviso_fica`).

## O que o Code não recebe ou simplifica

| Item | Efeito na simulação |
|---|---|
| Macho, alargador, mandrilhadora | Viram fresa de topo reto (`src/CncStudio.Core/Cam/CamHandoffCode.cs:226-250`) |
| Suporte e comprimento de corte | Vão no pacote, mas não entram no perfil de corte |
| Bruto em STEP | Não é desenhado; o Code avisa e usa o automático (`CamHandoffCodeTests.STEP_e_sem_bruto_avisam_e_usam_o_automatico`) |
| Morsa | Chega como texto, sem medidas |
| Placa do torno | Abertura e pega reais, corpo com medidas supostas (`CamHandoffCode.cs:125-126`, achado C11) |
| Mesmo T com dois diâmetros | Vale só o primeiro (`CamHandoffCode.cs:207`, achado C12) |

## Onde a simulação pode enganar

O programa do CAM começa com `G91 G28 Z0`. Depois disso o interpretador ignora os deslocamentos em X/Y até conhecer o Z de novo (`src/CncStudio.Core/Execution/MachineExecutor.cs:1015-1033`). O primeiro movimento registrado pode então ser a própria descida em rápido da furação. O simulador só acusa rápido no material a partir do segundo movimento (`src/CncStudio.Core/Simulation/MaterialSimulator.cs:297`).

Resultado de `provas/C2`, com aproximação 6 mm dentro do bloco:

| Programa | Acusado | Mensagem do CAM |
|---|---|---|
| 1 furo, Fanuc ou Siemens | Nada | "OK: G00 no material: nenhum (programa simulado)" |
| 2 furos, Fanuc ou Siemens | Só o segundo | "Grave: G00 entra no material" |

É o achado C1. `provas/C3` repetiu o programa de um furo com a opção `StartUnknown`, que o Code usa, e o resultado foi o mesmo.

## Ideia para o TO-BE

- Acusar rápido no material também no primeiro movimento, quando o ponto de partida é conhecido.
- Levar ao Code a peça pronta e a fixação como geometria.
- Incluir o material no pacote.

## Questões pendentes

- (Resolvida na revisão cruzada) A mesma regra esconde o primeiro rápido também no torno: rodado na prova P18, ver [interpretador e simulação](../CODE/simulacao-cnc.md).
- A janela do Code com o caso C1: lida no código, não aberta.
