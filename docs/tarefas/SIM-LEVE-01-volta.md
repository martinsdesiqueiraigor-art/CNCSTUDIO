# Volta SIM-LEVE-01: simulação mais leve no arrasto (torno) e no 4º eixo (fresa)

Ficha: `docs/tarefas/SIM-LEVE-01.md` (Igor escolheu fazer em 18/12). Fotos: project files `sim-leve-01/fotos/`. Medição: `sim-leve-01/medicao-simbench.cs` (`ROT=1` = com giro da mesa; `TOL=0.01` = perfil simplificado).

## O que mudou
**S0 · Medida antes.** Nativo (.NET, PC da nuvem) com o script acima e, no navegador, o diagnóstico que já existia (`cc.simdiag`). Nada novo no código para medir.

**S1 · Perfil do torno simplificado.** `LatheSolidRenderer.Simplified.cs`: com tolerância > 0, fatias seguidas com raio em reta (dentro da tolerância) viram um tronco de cone; degrau acima de 4 fatias por fatia continua parede; trechos que quase se encontram são emendados; a face cortada passa 0,2 fatia para os lados (sem fresta de pixel na emenda). Tolerância 0 = desenho de antes, idêntico (o desktop continua assim). A web usa 0,01 mm (normal) e 0,005 mm (definição alta).

**S2 · Arestas do torno sem procurar.** O próprio desenho informa as arestas (degraus, dobras acima de 20°, contorno da meia seção); o `FeatureEdges` não roda na peça do torno da web.

**S3 · Malha leve no arrasto e no play.** `SimulationScene.LatheLight`: 24 divisões e 0,05 mm enquanto arrasta ou no play; ao soltar ou pausar, a peça é refeita na qualidade normal. O teto do material no arrasto do torno caiu de 300 para 150 ms (igual à fresa).

**S3F · Fresa com 4º eixo (voxel).** `VoxelStock.Restore` marca só os blocos com voxel diferente (antes marcava todos e cada volta de passo refazia a peça inteira), como a SIM-FLUIDO-01 fez no mapa de alturas.

Commits: S3F sozinho; S1 a S3 juntos (Core e web mexem nas mesmas funções e foram conferidos juntos).

## Medidas
| | Antes | Depois |
|---|---|---|
| T1 malha da peça (vértices / MB) | 233 mil / 7,9 MB | 62 mil / 2,1 MB |
| T1 arestas por malha | 31 ms (procura) | 0 (prontas) |
| T1 voltar 1 passo + malha (nativo, grade PC) | 15-21 ms | 5-10 ms |
| Torno no navegador: arrastar a barra 30 posições em 1 s (exemplo REBAIXO_CANAL) | 6,0-6,5 s (travado) | 1,7-1,9 s |
| cam3 (4º eixo) voltar 1 passo + malha, nativo, celular / PC | 50 / 450 ms | 2 / 62 ms |
| cam3 simular do início ao fim, nativo, celular / PC | 0,2 / 2,2 s | igual (não mexido) |

## Conferido
- Suíte do Core: 2.765 aprovados, 2 pulados (já eram), teste mestre incluído; depois disso só o caminho simplificado mudou (face cortada na mesma reta) e a classe `SimLeve01Tests` rodou de novo: 7 verdes.
- 7 testes novos em `SimLeve01Tests`: tolerância 0 = malha antiga idêntica; T1 simplificada com 3× menos vértices e arestas prontas; perfil da face cortada dentro de 1,5× a tolerância em todas as fatias (0,005, 0,01 e 0,05); malha leve e volta à normal; voxel volta um passo marcando só os blocos tocados e chegando ao mesmo material.
- Navegador (Chromium sem tela, PC 1280×720): torno parado antes/depois (foto 1) e zoom na face cortada sem frestas (foto 2).

## Não deu para conferir
- Celular de verdade e toque real (Playwright usa o mouse).
- O `cam3` no navegador: o giro da mesa só chega pelo formulário do CAM web na mesma sessão (outra conversa trata disso); medido no nativo.
- Foto final depois do último ajuste (face cortada estendida na mesma reta): diferença de 0,01 mm, conferida pelo teste.

## Achado (ficha própria, se o Igor quiser)
- **Corte no voxel ainda é pesado para frente:** o `cam3` leva 2,2 s para simular na grade do PC (0,2 s na do celular) só com 56 movimentos. Cada carimbo da ferramenta (a cada meio voxel) corta o cilindro inteiro da ferramenta; com a mesa em B90 a ferramenta fica deitada e a caixa do cilindro é grande. Corrigir pede mudar o corte da simulação (varrer o trecho de uma vez, ou cortar só a parte que encosta no bruto): ficha G própria, como a ficha manda.
- A peça do torno com rosca (T1) continua com mais vértices que o resto: cada filete é um degrau de verdade.

## Testes alterados
Nenhum.

## Decisões pendentes
- S5 (Qualidade Rápida/Normal/Alta e rastro): não feita; só se o celular ainda pesar depois desta (com imagem de referência).
- Ficha própria para o corte do voxel (achado acima).
