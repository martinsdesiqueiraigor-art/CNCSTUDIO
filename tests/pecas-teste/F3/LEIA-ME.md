# F3: peça para o reconhecimento de regiões (só STEP)

Feita para a PECA-EXATA-01B (Igor, 29/12). As medidas são de projeto: o teste confere cada região contra esta tabela.
Bloco de 140 × 90 × 30. X para a direita e Y para baixo no desenho, a partir do canto de cima à esquerda. No modelo, o Y é para cima (y = 90 − Y) e o topo fica em Z0.

| Nome no programa | Medidas | Abre |
|---|---|---|
| Degrau 1 | X0 a 20, Y0 a 75, 8 de fundo | por cima, X−, Y+, Y− |
| Degrau 2 | X0 a 140, Y75 a 90, 14 de fundo | por cima, X+, X−, Y− |
| Bolsão 1 | X115 a 140, Y8 a 28, 8 de fundo, R5 | por cima, X+ |
| Bolsão 2 | X28 a 58, Y8 a 30, 10 de fundo, R5 | por cima |
| Bolsão 3 | X28 a 68, Y38 a 68, 12 de fundo, R5, ilha Ø12 em X48 Y53 | por cima |
| Janela | X68 a 88, Y8 a 28, passante, R5 | por cima e por baixo |
| Rebaixo Ø16 nº 1 | X102 Y18, 5 de fundo | por baixo |
| Rebaixo Ø16 nº 2 | X120 Y40, 5 de fundo | por cima |
| Furo Ø6 | Y34, Z−20, 15 de fundo mais a ponta da broca (118°) | X− |
| Furos Ø8 (2), 25 mm | o resto dos furos dos dois rebaixos | por cima e por baixo |
| Furo Ø8, 30 mm | X108 Y60 | por cima e por baixo |
| Furo Ø8 inclinado a 5° | X120 Y60 no topo, desce para Y menor | |
| Furo Ø8 inclinado a 15° | X132 Y60 no topo, desce para Y menor | |
| Furo Ø24 | X90 Y53, passante | por cima e por baixo |

Todo canto interno em pé tem R5: a peça dá para usinar na fresa (Igor, 29/12). A janela de canto vivo é testada com geometria própria, no Core.

Chanfro de 2 mm na borda de cima em Y0, de X20 a X140: não é região (o chanfro tem etapa própria).

`F3.py` é o desenho em texto. O Core não lê STEP: os testes desta peça ficam em `tests/CncStudio.Step.Tests`, que rodam à mão (não rodam no GitHub).

`F3.casillas-ferramentas` é o banco para abrir a peça no programa: fresas Ø16, Ø8 e Ø6 e brocas Ø8 e Ø20. Os dados de corte são só para o teste, não vêm de catálogo.
