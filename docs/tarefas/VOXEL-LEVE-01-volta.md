# Volta VOXEL-LEVE-01: corte do voxel leve (fresa com 4º eixo / 3+2)

Ficha: `docs/tarefas/VOXEL-LEVE-01.md` (OK do Igor em 18/12). Medição: project files `voxel-leve-01/medicao-voxel.cs` (`save` guarda o material, `compare` compara).

## O que mudou
**S0 · Medida antes.** Material final de hoje guardado (bits) para `cam3`, `F1-lateral` e `F1-unico`, grades do celular e do PC, fora do repositório.

**S1 · Volume varrido.** `VoxelStock.TrySweep`: com a mesa parada no trecho (3+2), cada voxel da caixa do trecho é testado uma vez ("existe um ponto do trecho em que ele está dentro da ferramenta?") pela interseção de intervalos: altura no eixo (linear) e distância ao eixo (quadrática). Exato com fundo plano em qualquer direção e, com ponta esférica, toroidal ou cônica, de lado (perpendicular ao eixo) ou em mergulho (ao longo do eixo). Nos outros casos (ponta redonda inclinada, ou a mesa girando no trecho) fica o carimbo de antes. `VoxelSimulator.CutPiece` tenta o varrido primeiro.

**S2 · Pular o vazio.** No carimbo e no varrido, 64 voxels vazios seguidos são pulados de uma vez. O pulo de blocos 16³ vazios não foi feito: com o varrido não fez falta.

S1 e S2 num commit (o mesmo laço de `VoxelStock`).

## Medidas (nativo, PC da nuvem)
| | celular (grade 160) antes → depois | PC (grade 320) antes → depois |
|---|---|---|
| cam3 simular tudo | 219 → 49 ms | 1.809 → 134 ms |
| cam3 em pedaços (como o play) | 197 → 55 ms | 1.809 → 161 ms |
| F1-unico simular tudo | 122 → 48 ms | 1.253 → 286 ms |
| F1-lateral (só furos) | 1 → 1 ms | 14 → 8 ms |

Material final comparado com o de antes: só voxels **a mais** removidos na borda do corte (o carimbo a cada meio voxel deixava farelo entre carimbos): cam3 3 e 21, F1-unico 93 e 470 (de milhões), F1-lateral 0; nenhum voxel a menos. Cortar em pedaços dá bits idênticos a cortar de uma vez (nos três programas e nas duas grades).

## Conferido
- Suíte do Core: 2.818 aprovados, 2 pulados (já eram), teste mestre incluído. Nenhum teste existente mudou (`VoxelTests`, `CamVoxel01Tests` etc. passaram como estavam).
- 10 testes novos em `VoxelLeve01Tests`: varrido = carimbo fino (1/8 de voxel) com o varrido contendo todos os carimbos e no máximo 0,5% a mais na borda (topo, rampa, toroidal, esférica de lado, mergulho, ferramenta deitada); 2 e 7 pedaços = bits idênticos; ponta redonda inclinada fica para o carimbo sem mexer em nada.

## Não deu para conferir
- O `cam3` no navegador e no celular de verdade: o giro da mesa só chega pelo formulário do CAM web na mesma sessão. No navegador (sem AOT) os tempos ficam algumas vezes maiores que os da tabela.
- 3D do desktop (.exe): usa o mesmo Core, fica mais rápido junto; sem mudança de tela.

## S4 (qualidade): decisão do Igor
Ganho de 4× no celular e 13× no PC no `cam3`. Dá para usar parte em qualidade: celular com a grade "alta" (240 por lado) como padrão custaria por volta de 3× o tempo de agora no celular (ainda abaixo do de antes). Não feito: fica para o Igor decidir depois de testar.

## Testes alterados
Nenhum.

## Decisões pendentes
S4 (grade mais fina como padrão) ou não.
