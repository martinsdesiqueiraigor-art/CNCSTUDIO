# Simulação CNC

Commit auditado: 0d5765b

A simulação confere o programa lido, não a máquina. Remoção de material: ver [remocao-material.md](remocao-material.md).

## Trajetória

Cada `Move` guarda início, fim, modo, linha, avanço e ferramenta. O arco fica exato e só vira segmentos na hora de usar, por erro de corda e no máximo 10° (`src/CncStudio.Core/Trajectory/Move.cs:123-149`).

Com `StartUnknown` (usado pelas duas telas), o primeiro movimento reto começa no próprio destino, sem traço vindo do zero. Depois de G28, G30 ou G53, o primeiro bloco com Z não é desenhado.

## Tempo

`t = L / F × 60`, com `t` em segundos, `L` em mm e `F` em mm/min. O G00 usa a velocidade de rápido (padrão 10.000 mm/min). G04 soma. **Não há aceleração.** Corte sem F não entra na estimativa; no play usa 1000 mm/min só para aparecer (`src/CncStudio.Core/Trajectory/MoveTiming.cs`).

Classificação: Validada para a conta (`StatisticsTests`, 12 casos). A diferença para o tempo real não foi medida.

## Limites de curso

`TravelLimits.Check` (`src/CncStudio.Core/Execution/TravelLimits.cs`) avisa o primeiro movimento que passa do limite em cada eixo e quantos passam. Validada por `TravelLimitsTests` (4). Compara em coordenadas do programa. A web não recebe limites (B16).

## O que o simulador vê e o que não vê

| Situação | Fresa, peça parada | Fresa, peça girada | Torno |
|---|---|---|---|
| G00 dentro do material | Sim | **Não** (B4) | Sim |
| Primeiro movimento do programa em G00 | **Não** (B3) | Não | **Não** (B3) |
| Primeira descida depois de G28/G53 com Z | **Não** (B2) | Não | **Não** (B2, por leitura). Com `G28 U0 W0` a ferramenta fica na posição antiga e o rápido seguinte parte dela |
| G00 abaixo de Z0 | Aviso | Aviso | Não se aplica |
| Corte além da peça pronta | Não no Code; só no CAM | Não | Não no Code |
| Porta-ferramenta e haste | Não no Code; porta conferido no CAM | Não | Suporte e barra conferidos |
| Aresta de trás da pastilha | – | – | Sim, com pastilha cadastrada |
| Morsa, grampo, placa | Só desenho no 3D. A Conferência do setup compara pontas de cortes, no desktop | Igual | Igual, com castanha e folga de 2 mm |
| Máquina (cabeçote, mesa, torre) | Não | Não | Não |
| Fuso parado, avanço exagerado | Não | Não | Não |
| H ou D errado | Não (B14) | Não | Não |

Provas: `nc`, `nc2` e `nc3` da prova B; `RenderingTests.G00DentroDaBarraEhColisaoMasOPrimeiroMovimentoNao`; `CodeTorno01Tests.Barra_grossa_em_furo_pequeno_avisa_suporte`; `CodeTorno01Tests.Mergulho_com_VCMT_avisa_aresta_de_tras_na_linha_do_mergulho`.

A Conferência do setup (`src/CncStudio.Core/Setup/SetupReview.cs:44`) usa só começo e fim de movimentos que não são rápidos. Um G00 na castanha e a barriga de um arco não entram. `SetupReviewTests` (15) passou.

## Precisão

O material tem o erro da grade (ver [remocao-material.md](remocao-material.md)). A trajetória é `double`. Um arco com raios de início e fim diferentes em mais de 0,01 mm gera aviso.

## Desempenho medido

Prova `perf`, .NET 10.0.16, 4 núcleos Xeon 2,30 GHz, uma execução, com outros processos na mesma máquina. "Análise" vai do texto aos avisos. "Simular" é o programa inteiro, sem desenhar.

| Programa | Movimentos | Análise | Simular 200 | Simular 400 | Simular 800 |
|---|---|---|---|---|---|
| F1 (fresa) | 6.332 | 58,9 ms | 89,9 ms | 240,1 ms | 522,6 ms |
| Acabamento 3D sintético | 12.122 | 43,1 ms | 43,5 ms | 198,6 ms | 946,9 ms |
| T1 (torno) | 214 | 1,2 ms | 15,8 ms na primeira, cerca de 8 ms depois; a grade não muda o torno | | |
| Sintético de 200 mil blocos | 200.002 | 513 a 679 ms | – | 985 a 1.315 ms | – |

Voxel, 1.000 passes com a peça a 90°: 23 ms (voxel 0,625 mm), 45 ms (0,417 mm) e 120 ms (0,313 mm).

Não foram medidos quadros por segundo, navegador, celular nem Windows.

## Classificação

| Função | Classificação |
|---|---|
| Trajetória e play | Validada no Core (`SimulationTests`, `SimFluido01Tests`, `StartUnknownTests`) |
| G00 no material, fresa e torno | Parcial (B2, B3) |
| G00 no material, peça girada | Ausente (B4) |
| Limites de curso | Validada no Core; ausente na web |
| Conferências do torno | Parcial: sem placa durante a simulação |
| Colisão com máquina e fixação | Ausente |

## Ideia para o TO-BE

- Conferir a primeira descida supondo que ela vem de cima, na vertical do XY conhecido.
- Conferir G00 em voxel com o mesmo `TrySweep`, sem cortar.
- Trocar o "✓ nenhum" por "conferido, menos N descidas" enquanto isso não existir.

## Questões pendentes

- Tempo real de máquina e desempenho na tela.
- Se o ponto de partida suposto do torno, sem Setup, esconde outros rápidos além do primeiro.
