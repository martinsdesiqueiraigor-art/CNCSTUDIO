# Remoção de material

Commit auditado: 0d5765b

São três representações, escolhidas por `SimulationFactory` (`src/CncStudio.Core/Simulation/SimulationFactory.cs:91-187`).

| Modelo | Quando | Dado guardado | Não representa |
|---|---|---|---|
| Mapa de alturas (`HeightMap`) | Fresa com a peça parada | Uma altura `float` por célula XY e a ferramenta que cortou | Rebaixo por baixo, corte de lado |
| Voxel (`VoxelStock`) | Peça girada ou bruto redondo deitado | 1 bit por cubo, blocos de 16³ | Detalhe menor que o voxel |
| Barra de revolução (`TurningStock`) | Torno | Raio externo, interno e um vão por fatia em Z | Chaveta, hélice da rosca, mais de um vão por fatia |

## Mapa de alturas

- Célula `c = maior lado do bruto / N`, com `N` = 200, 320, 400 ou 800 (`HeightMap.cs:417`).
- Uma célula é cortada quando o **centro** dela está sob a ferramenta: `z(célula) = min(z atual, z da ferramenta ali)` (`CutDisc` `:297`, `CutProfile` `:352`).
- O percurso é carimbado a cada meia célula (`MaterialSimulator.cs:342-358`) e arcos usam tolerância de 0,25 célula.
- Aceita fresa de topo, esférica, toroidal e cônica pelo perfil (`ToolProfile`).
- O corte para no fundo do bruto: atravessar a peça não aparece como excesso.
- Sem bruto informado, cria um: topo em Z0, margem do raio + 5 mm e 5 mm abaixo do corte (`HeightMap.cs:432-454`).
- Voltar no tempo usa pontos de retorno em até 24 MB (`MaterialSimulator.cs:61-67`).

## Voxel

- Voxel mínimo de 0,05 mm; limites de 320 por lado e 16 milhões no PC (`SimulationFactory.cs:102`).
- `TrySweep` (`VoxelStock.cs:313`) retira de uma vez o volume varrido nos casos com a mesa parada. O resto usa carimbos a cada meio voxel ou 1° (`VoxelSimulator.cs:267-300`).
- Só 25 mm da ferramenta cortam (`VoxelSimulator.cs:18`), seja qual for o comprimento real.
- G00 não corta e não é conferido (B4).

## Torno

- Fatia de 0,05 mm, com no máximo 1.500 fatias (`TurningStock.cs:24-28`). Numa barra de 80 mm deu 0,0533 mm na prova.
- Com pastilha cadastrada, corta pela forma dela; sem cadastro, só pela ponta.
- A rosca é desenhada com dente de 60° em anéis. Peça solta depois de facear ou sangrar é retirada (`DropFaced`, `:507`).

## Erro medido

Prova `vol`. Rasgo reto de 60 mm, 5 mm de fundo; volume exato `V = L·D·p + π·(D/2)²·p` (`L` comprimento, `D` diâmetro, `p` profundidade).

| Célula | Ø10, Y40,0 | Ø10, Y40,1 | Ø3, Y40,0 | Ø3, Y40,1 |
|---|---|---|---|---|
| 0,500 mm | +0,07% | -0,01% | +0,50% | -0,04% |
| 0,3125 mm | +0,11% | -0,03% | **+4,20%** | **-6,03%** |
| 0,250 mm | +0,07% | -0,01% | -0,04% | -0,04% |
| 0,125 mm | -0,01% | +0,02% | -0,04% | +0,03% |

O erro depende de como a borda cai na grade, não só do tamanho da célula. Com 0,3125 mm, o rasgo de Ø3 saiu com 3,125 ou 2,813 mm de largura. A parede pode errar até cerca de meia célula de cada lado, e o desenho liso não mostra isso.

| Outro modelo | Medida | Erro |
|---|---|---|
| Voxel 0,625 / 0,3125 / 0,25 mm | Mesmo rasgo Ø10 | +0,40% / +0,11% / +0,07% |
| Torno, Ø50 para Ø40 em 30 mm | 21.224,6 contra 21.205,8 mm³ | +0,09% |

## Classificação

| Função | Classificação | Prova |
|---|---|---|
| Mapa de alturas | Validada | `SimulationTests.CorteRetoDeixaUmCanalDaLarguraDaFerramenta`, `RunToMoveDaOMesmoMaterialQuePassoAPasso`; prova `vol` |
| Voxel, volume | Validada | `VoxelTests.FuroVerticalTiraUmCilindro`, `CorteComPecaGiradaRetiraMaterialNaLateral`, `VoxelLeve01Tests` |
| Torno | Validada | `RenderingTests.TorneamentoExternoBaixaORaio`, `SimTorno01Tests`; prova `vol` |
| Hélice da rosca no 3D | Ausente | Limite também dito em `docs/produtos/code-web.md` |

## Questões pendentes

- Erro em superfícies inclinadas e com fresa esférica não foi medido.
- Uso de memória em peças grandes não foi medido.
