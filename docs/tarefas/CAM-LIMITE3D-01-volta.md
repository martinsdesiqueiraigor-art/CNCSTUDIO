# CAM-LIMITE3D-01 — Volta (limite de área nas operações 3D)

Ficha G aprovada pelo Igor (29/11, 05:30); imagem da tela aprovada às 05:39 (quadro, "CAM fresa — limite de área nas operações 3D"). Base: `dev` em `f278a7b`. Commits: a (Core), b (tela), c (F1 e roteiro). Os 8 G-codes de referência e o `F1-lateral.nc` não mudaram. O formato do arquivo é o mesmo (dois campos opcionais).

## Fatia a: Core
- O limite é o contorno da operação (`ContourIndex`; −1 = peça inteira, como antes). `Surface3DParams` ganha `Containment` ("dentro": a ferramenta inteira fica dentro, padrão; "centro": o centro anda até o limite) e `BoundaryOffset` (folga em mm, + para fora).
- `CamSurface3D.Region`: o contorno é deslocado pela contenção e pela folga; o resultado é o caminho permitido ao centro da ferramenta. Contorno aberto, inexistente ou pequeno demais para a ferramenta: a operação não gera e diz por quê.
- Acabamento (`SurfaceFinish.Raster`): a varredura cobre só a caixa do limite, e as amostras fora dele não cortam; entre trechos, sobe como já fazia.
- Desbaste (`SurfaceRoughing.Run`): a área varrida passa a ser o limite; fora dele não corta.
- Aviso Info na operação: "Limite: contorno N (…, folga … mm); fora dele não corta."
- Arquivo: `contencao` e `folgaLimite` só são gravados quando diferem do padrão. Sem limite, o arquivo e o programa ficam iguais aos de antes.
- Testes novos (`CamLimite3D01Tests`, 5): contenção e folga no acabamento; sem limite o programa é o de antes; desbaste só dentro; limite que não cabe, aberto ou inexistente; arquivo.

## Fatia b: tela
- Aba Estratégia das operações 3D: seção "Limite de área", com a lista "Peça inteira" mais os contornos do desenho. Com um limite escolhido aparecem "Contenção" (Ferramenta dentro / Centro no limite) e "Folga do limite".
- Selo "limite" na árvore, com a explicação na dica. No 3D o contorno escolhido aparece destacado, como nas outras operações.

## Fatia c: F1
- O `F1Part` ganha o contorno do rebaixo Ø40 da calota (X27 Y6), usado como limite da **operação 10** (acabamento 3D, ferramenta inteira dentro).
- **Diferença da ficha:** a operação 7 (desbaste 3D com T1 Ø16) ficou **sem limite**. Entre a calota (Ø32,5) e a parede do rebaixo sobram 3,75 mm, onde a Ø16 não cabe; com o limite ela não corta nada e o resto (op. 8) perde o bruto de que depende. Na peça inteira ela desbasta o bolsão, como antes.
- Referências regravadas (`F1_REGRAVAR=1`): `F1.nc` de 8916 para 6066 linhas e `F1-unico.nc` de 8935 para 6085. Só a operação 10 mudou: de 3606 para 756 linhas. Também foram regravados os dois `.casillas-job`.
- Roteiro: nova parte F.
- Core 2321 verdes no portão; teste mestre (8 G-codes) intacto; F1 sem rápido no material nem gouge.

## Limites
- O limite é um contorno do desenho; ainda não dá para escolher a borda de uma face no 3D.
- A contenção usa o raio da ferramenta. A sobra radial do desbaste continua sendo aplicada sobre a peça.
- Um app anterior abre o trabalho sem o limite (varre a peça inteira).
