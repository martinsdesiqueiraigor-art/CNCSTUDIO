# CAM-VOXEL-01 — Volta (resto, "começar no material" e peça × bruto com face girada)

Ficha G aprovada pelo Igor (29/11, 04:27). Base: ramo da TESTE-F1-02 (#239, `233a6d8`, sobre `9dd3aef`): este PR leva também o commit do #239 até ele entrar no `dev`. Commits: a (Core), b (tela), c (F1 num trabalho só). Nenhum G-code de referência mudou; formato do arquivo igual.

## Fatia a: Core
- `VoxelStock.TopMap()`: vista de cima do voxel como grade de alturas (mesma origem e célula do voxel): em cada coluna, o topo do material mais alto; coluna vazada fica vazia. O topo é limitado ao topo pedido do bruto (a grade arredonda Nz para cima: sem isso o material parecia 0,3 mm acima do bruto e o "começar no material" do faceamento recusava). `HeightMap.Load` (interno) carrega as alturas.
- `CamStockTimeline`: com voxel, resto e "começar no material" valem em operação **sem face girada** (`TopBefore`: restaura o voxel da última operação com estado e tira a vista de cima). Em face girada: "…em face girada … ainda não vale; fica pelo digitado". `TopView()` público.
- `CamStockCompare`: com voxel compara a vista de cima (antes: "indisponível"); `VoxelTopOnly` para a tela.
- **Medido na F1 num trabalho só:** voxel de 0,388 mm; bruto por operação ≈ 6 s; resto tira 9203 mm³ (grade de 0,31 mm no F1 de 3 eixos: 9260 mm³, −0,6%); peça × bruto sem gouge. Não foi preciso subir a resolução.
- Testes novos (`CamVoxel01Tests`, 4): vista de cima com bolsão, furo lateral e coluna vazada; topo da vista igual ao do bruto; F1 num trabalho só (resto ±5% do de 3 eixos, faceamento sem nota, peça × bruto sem gouge); resto em face girada diz o motivo.
- **Alterado com autorização do Igor (29/11, 04:36):** `CamStockStartTests.Voxel_gera_pelo_digitado_e_avisa` passa a usar a operação de face girada (Contorno A90 C45), que continua pelo digitado com o aviso "em face girada"; a de topo agora usa o material (coberta pelo teste da F1).
- Core 2315 verdes no portão da fatia a.

## Fatia b: tela
- Aba Verificação com voxel: aviso amarelo "comparação vista de cima; furos e paredes laterais não entram" e o 3D da comparação com as alturas da vista de cima (antes usava a grade, que não existe com voxel). Texto da aba Alturas em face girada atualizado. App sem avisos.

## Fatia c: F1 num trabalho só
- `F1-unico.casillas-job` + `F1-unico.nc` (O1003) + `F1-unico.maquina.json`: as 13 operações do F1, os 2 furos laterais em B−90 e o chanfro de cima. `F1Tests` ganha o caso (gera igual, sem rápido diagonal nem no material, peça × bruto sem gouge — agora também com voxel —, furos na face X+). Comparado ao `F1.nc`: todas as seções iguais menos o resto (3974 → 3949 linhas; grade × voxel) e o fim da furação Ø6,8 (o programa continua).
- `F1-roteiro`: parte E.
- Core **2316 verdes**; 8 G-codes intactos; `F1.nc` e `F1-lateral.nc` intactos.

## O que o Igor confere no .exe (`F1-roteiro`, parte E)
1. Perfil B ativo, abrir `F1-unico`: 15 operações prontas, resto sem erro.
2. Código NC igual ao `F1-unico.nc`.
3. Verificação: aviso "vista de cima", sem gouge. Code: 0 erros, furos laterais na face X+.

## Conferido no .exe (29/11, 05:03, `Testar PR.cmd 240`)
- Parte E: `F1-unico` abre com 15 operações prontas e bruto por operação calculado (voxel). Resto (op. 8) gera: 9,2 cm³ tirados. Faceamento com "Material (bruto que sobrou)" sem recusa.
- Código NC copiado da tela: idêntico ao `F1-unico.nc` (8935 linhas).
- Verificação: aviso amarelo "comparação vista de cima"; fim do programa com gouge 0,0 cm³ e 96,2% dentro da tolerância.
- Enviado ao Code: 0 erros; no fim, a peça inteira com os 2 furos Ø6 na face X+.
- Parte D (#239): `F1-lateral` com 2 operações prontas; G-code idêntico ao `F1-lateral.nc` (G0 B-90.).

## Limites
- Resto e "começar no material" ainda não valem em operação de face girada.
- Peça × bruto com voxel só de cima: gouge em parede lateral não aparece.
- Célula do voxel (0,388 mm na F1) maior que a da grade (0,31 mm).
