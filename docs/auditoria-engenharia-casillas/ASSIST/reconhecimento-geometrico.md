# Reconhecimento geométrico

Commit auditado: 0d5765b

## Entrada da peça

| Origem | Caminho | O que chega ao Assist |
|---|---|---|
| STEP | `StepMeshReader.Read` (`src/CncStudio.Step/StepMeshReader.cs:30`) > `CamJobPart.Place` > `MeshFeatures.Analyze` > `StepPlanSource.FromMesh` | Malha de triângulos, já girada e com o topo em Z0 |
| STL | `StlReader`, mesma sequência (`src/CncStudio.App/Modules/JobView.Part3D.cs`, `ReadPartStep`) | Malha |
| DXF | `DxfImporter` | Contornos 2D, sem profundidade |
| Torno | Perfil do `LatheJob`, vindo de DXF (`LatheContours.FromDxf`) ou modelo 3D (`LatheRevolution.FromMesh`) | Perfil externo, furo, canais de face e bruto |

**O Assist não tem acesso às faces e arestas originais do CAD.** O leitor de STEP entrega só triângulos (`StepMeshReader.cs:22`). Tolerâncias, roscas, cores, nomes e montagem do arquivo se perdem ali. As "faces" usadas depois são reconstruídas da malha.

## Da malha às faces

`MeshFeatures.Analyze` (`src/CncStudio.Core/Cam3D/MeshFeatures.cs:117`) solda vértices e junta triângulos vizinhos enquanto a dobra é menor que 30° (`:187-196`).

| Critério | Valor | Linha |
|---|---|---|
| Desvio linear da malha STEP | 0,05 mm | `StepMeshReader.cs:30` |
| Desvio angular da malha STEP | 0,2 rad | `StepMeshReader.cs:30` |
| Dobra que separa duas faces | 30° | `MeshFeatures.cs:117` |
| Face plana: normais em torno da média | 3° | `MeshFeatures.cs:549` |
| Cilindro: erro médio do círculo | até 2% do raio | `MeshFeatures.cs:585` |
| Furo ou ressalto completo | arco de 300° ou mais | `MeshFeatures.cs:626-628` |
| Furo vertical | componente Z do eixo ≥ 0,99 (cerca de 8° de folga) | `StepPlanSource.cs:98` |
| Tolerância geral do Assist | 0,05 mm | `StepPlanSource.cs:33` |

Consequência da folga do eixo: um furo inclinado até cerca de 8° é tratado como vertical.

## Da face à forma usinável (STEP)

```mermaid
flowchart TD
  F["Face da malha"] --> T{"Tipo"}
  T -->|"furo de eixo Z"| H["Círculo, profundidade = topo da peça − fundo do furo"]
  T -->|"furo inclinado"| N["Fora, com nota"]
  T -->|"plano para cima, abaixo do topo"| L{"Borda de fora"}
  L -->|"sobe em volta"| P["Bolsão; laços internos que sobem viram ilhas"]
  L -->|"desce em volta, com parede e nada mais alto fora"| S["Degrau aberto"]
  L -->|"mista"| O["Bolsão aberto: fora, com nota"]
  T -->|"plano para baixo"| D["Fora, com contagem em nota"]
  T -->|"superfície curva"| C["Fora, com nota"]
```

- **Contorno da peça:** o maior laço entre todas as faces (`StepPlanSource.cs:57-71`).
- **Furos:** `StepPlanSource.cs:98-102`.
- **Degrau aberto:** `StepPlanSource.cs:136-149`; exige que nada mais alto exista por fora (`:241`).
- **Arcos:** a malha vira segmentos retos; `StepCorners` refaz arcos com ajuste de 0,02 mm e desvio máximo de 0,06 mm (`src/CncStudio.Core/Cam/StepCorners.cs`).

Fórmula da profundidade: `p = Zt − Zf`, onde `Zt` é o topo da peça e `Zf` é o ponto mais baixo da face do furo. **Ela não considera onde o furo começa.** É a causa do achado C3.

## DXF

O DXF não informa profundidade. O planejador supõe furo e contorno com a espessura inteira, e bolsão com metade (`src/CncStudio.Core/Assist/Planner.cs:804`). O usuário precisa digitar todas antes de aplicar. Unidade diferente de milímetro é convertida quando o arquivo a informa (`src/CncStudio.Core/Cam/DxfImporter.cs:200`).

`ContourAudit` recusa contorno aberto que envolve outros, auto-interseção, cruzamento e duas peças grandes. Contorno repetido só gera aviso.

## Torno

`LathePlanShapes.Read` (`src/CncStudio.Core/Assist/LathePlanShape.cs:52`) trabalha sobre o perfil do trabalho, com tolerância de 0,001 mm. Modelo 3D vira perfil em `LatheRevolution.FromMesh` (`src/CncStudio.Core/Cam/LatheRevolution.cs:36`), que recusa peça que não parece de revolução e avisa sobre rasgos e furos transversais.

Ficam fora: tubo (`:63`), barra menor que a peça (`:70`), furo que não começa na face, furo sem parede reta (`:131`), canal de face com parede inclinada (`:199`), rosca e alívio.

## Reconhecimento próprio do CAM

O CAM tem outro reconhecedor de furos, `HoleRecognizer` (`src/CncStudio.Core/Cam3D/HoleRecognizer.cs:34`), usado no painel "Furação reconhecida". O Assist não o usa.

| Caso | Assist | CAM |
|---|---|---|
| Rebaixo concêntrico | Aceita como dois furos | Recusa: "furo com degrau" (`:48-55`) |
| Furo com fundo cônico | Aceita pela parede reta | Recusa (`:64`) |
| Forma dentro do furo | Não confere | Recusa (`:57`) |
| Furo aberto só por baixo | Aceita, com broca desde o topo da peça | Aceita, com broca desde o topo do furo |

## Casos em que falha

| Caso | Resultado | Prova |
|---|---|---|
| Furo cego que abre por baixo | Assist: atravessa material que deveria ficar. CAM: aproximação dentro da peça | Achados C2 e C3; rodado em `provas/C` e `probe-C2` |
| Rebaixo concêntrico | Duas brocas; o fundo do rebaixo fica cônico | C7; rodado em `probe-C` |
| Furo inclinado mais de 8° | Fora, com nota | `StepPlanSource.cs:103-105` |
| Bolsão aberto em um lado | Fora, com nota | `AssistStepF1Tests.Bolsao_aberto_fica_fora_com_aviso` |
| Superfície 3D, raio de fundo, face inclinada | Fora, com nota | `StepPlanSource.cs:113-115` |
| Rosca no CAD | Vira furo liso | A malha não leva essa informação |

O probe-C montou malhas de revolução com 96 divisões e passou por `StepPlanSource.FromMesh`, `AssistPlanner.Plan`, `PlanReview.Review` e `CamJobBuilder.BuildFrom`. Não passou pelo leitor de STEP.

## Ideia para o TO-BE

- Conferir se o furo abre para cima antes de aceitá-lo.
- Tratar rebaixo como uma forma própria, com fundo plano.
- Levar as faces do CAD, e não só triângulos, ao reconhecimento.

## Questões pendentes

- Efeito dos chanfros e raios pequenos na borda do furo sobre o reconhecimento: não medido.
- Precisão em peças muito grandes ou muito pequenas com o desvio fixo de 0,05 mm: não medida.
