# CAM-3D-01 — Volta (desbaste e acabamento 3D como operações do Trabalho)

Ficha G, imagem aprovada pelo Igor (28/11, 19:39, artboard `CAM-3D-Arvore`), fatia a autorizada (19:40). Referência: Fusion (3D Adaptive/Pocket e Parallel).

## Fatia a: Core (`ac37413`)
- **Contato da ferramenta com a malha** (`Cam3D/SurfaceCutters.cs`, novo): `FlatCutter` (fresa de topo, exato: vértice dentro do disco, face no ponto mais alto do disco, aresta cortada pelo círculo) e toroidal (disco central de raio R − rc + anel de 72 esferas de raio rc). A esférica segue o `DropCutter` (agora com a interface `ITipCutter`).
- **Desbaste por níveis** (`SurfaceRoughing.Run`, novo; o `ByLevels` antigo segue igual para a aba Modelo 3D): fresa de topo, toroidal ou esférica; a sobra na parede engrossa a ferramenta inteira; a área em XY pode ser o bruto do trabalho (fora da peça, corta até o fundo).
- **Duas operações do Trabalho** (`JobOpKind.Rough3D` e `Finish3D`, `Surface3DParams`, `CamSurface3D`): desbaste (passo lateral, sobra na parede e no fundo; passe em Z das Alturas) e acabamento por varredura (passo lateral, tolerância; só esférica). Área do desbaste = bruto do trabalho + raio + 1 mm (cada passada começa fora do material).
- **Forma da ferramenta**: tipo e raio de canto copiados do banco ao escolher o T (`ToolBankPick.Apply`). Sem tipo, tipo errado, ou toroidal sem raio de canto: erro, código não sai.
- **Malha da peça**: `CamJob.PartMesh` (fora do arquivo), preenchida pela tela. Sem ela: erro "abra a peça 3D".
- **Campos vazios ao nascer**: passo lateral, sobras (desbaste) e tolerância (acabamento). Arquivo: `surface3d` (sem versão nova, regra de 28/11).

## Testes
- Novo `Cam3D01Tests` (6): topo no plano, na rampa e no degrau; toroidal na rampa inclinada fora das amostras do anel (nunca acima da conta, no máximo 0,01 abaixo); desbaste com topo sobre uma cúpula nunca abaixo da superfície + sobra (amostrado ao longo de cada corte) e corta até o fundo fora dela; operações no programa do trabalho (passada começa fora do bruto; o pacote leva a esférica); sem malha, tipo errado, sem tipo, toroidal sem raio de canto; arquivo.
- Nenhum teste existente mudou. Core **2294 verdes**, 8 G-codes intactos. App compila sem avisos.

## Fatia b: tela (este commit), plano aprovado (28/11, 19:54)
- Operações ▾ ganha o grupo **3D** com "Desbaste 3D por níveis" e "Acabamento 3D por varredura" (apagados sem peça 3D, com o motivo).
- Aba Estratégia das duas: passo lateral (vazio ●), sobras (desbaste) ou tolerância (acabamento), linha da forma da ferramenta vinda do banco e cúspide teórica da esférica.
- A tela passa a malha da peça (já posicionada) ao trabalho ao ler o STEP/STL, e à cópia usada pelo bruto por operação; esquecer a peça limpa a malha.
- **Testes alterados (autorizados pelo Igor, 28/11, 19:58):** `CamPaletteTests.Grupos_na_ordem_e_3D_definido_mas_oculto` (agora confere o grupo 3D visível, as duas operações e o apagado sem peça) e `CamPaletteTests.Faixa_tem_as_mesmas_operacoes_da_lista_antiga_uma_vez_cada` (conta sem os 2 botões 3D, que não estão na lista antiga).
- Core **2294 verdes**; App sem avisos. Menu visto no Xvfb (grupo 3D apagado sem peça); 3D e STEP não abrem aqui.

## O que o Igor confere no .exe
1. Trabalho com peça STEP de superfície curva: Operações ▾ → 3D → Desbaste 3D com fresa de topo do banco (passo, sobras); depois Acabamento 3D com esférica (passo, tolerância).
2. As duas na árvore, no Código NC, no bruto por operação; simulação no Code: desbaste deixa a sobra, acabamento chega na superfície.
3. Ferramenta sem tipo no banco ou de tipo errado: erro e código não sai.

## Limites
- Direção da varredura e das passadas do desbaste: só X. Desbaste desce na vertical no começo de cada trecho que não sai de fora (como o antigo).
- Só a ponta é conferida contra a peça (haste e suporte, não). Nada em máquina.
