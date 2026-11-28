# CAM-3D-01 — Volta (desbaste e acabamento 3D como operações do Trabalho)

Ficha G, imagem aprovada pelo Igor (28/11, 19:39, artboard `CAM-3D-Arvore`), fatia a autorizada (19:40). Referência: Fusion (3D Adaptive/Pocket e Parallel).

## Fatia a: Core (este commit)
- **Contato da ferramenta com a malha** (`Cam3D/SurfaceCutters.cs`, novo): `FlatCutter` (fresa de topo, exato: vértice dentro do disco, face no ponto mais alto do disco, aresta cortada pelo círculo) e toroidal (disco central de raio R − rc + anel de 72 esferas de raio rc). A esférica segue o `DropCutter` (agora com a interface `ITipCutter`).
- **Desbaste por níveis** (`SurfaceRoughing.Run`, novo; o `ByLevels` antigo segue igual para a aba Modelo 3D): fresa de topo, toroidal ou esférica; a sobra na parede engrossa a ferramenta inteira; a área em XY pode ser o bruto do trabalho (fora da peça, corta até o fundo).
- **Duas operações do Trabalho** (`JobOpKind.Rough3D` e `Finish3D`, `Surface3DParams`, `CamSurface3D`): desbaste (passo lateral, sobra na parede e no fundo; passe em Z das Alturas) e acabamento por varredura (passo lateral, tolerância; só esférica). Área do desbaste = bruto do trabalho + raio + 1 mm (cada passada começa fora do material).
- **Forma da ferramenta**: tipo e raio de canto copiados do banco ao escolher o T (`ToolBankPick.Apply`). Sem tipo, tipo errado, ou toroidal sem raio de canto: erro, código não sai.
- **Malha da peça**: `CamJob.PartMesh` (fora do arquivo), preenchida pela tela. Sem ela: erro "abra a peça 3D".
- **Campos vazios ao nascer**: passo lateral, sobras (desbaste) e tolerância (acabamento). Arquivo: `surface3d` (sem versão nova, regra de 28/11).

## Testes
- Novo `Cam3D01Tests` (6): topo no plano, na rampa e no degrau; toroidal na rampa inclinada fora das amostras do anel (nunca acima da conta, no máximo 0,01 abaixo); desbaste com topo sobre uma cúpula nunca abaixo da superfície + sobra (amostrado ao longo de cada corte) e corta até o fundo fora dela; operações no programa do trabalho (passada começa fora do bruto; o pacote leva a esférica); sem malha, tipo errado, sem tipo, toroidal sem raio de canto; arquivo.
- Nenhum teste existente mudou. Core **2294 verdes**, 8 G-codes intactos. App compila sem avisos.

## Fatia b (próximo plano)
- Grupo "3D" no Operações ▾, aba Estratégia das duas operações, árvore, a tela passar a malha da peça ao trabalho (também na cópia do bruto por operação).

## Limites
- Direção da varredura e das passadas do desbaste: só X. Desbaste desce na vertical no começo de cada trecho que não sai de fora (como o antigo).
- Só a ponta é conferida contra a peça (haste e suporte, não). Nada em máquina.
