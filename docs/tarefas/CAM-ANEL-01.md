# Ficha CAM-ANEL-01: bolsão em anéis sem miolo
Tamanho: G · Base: origin/dev em 53b01e9 · Ramo: ajuste-CAM-ANEL-01 · Aprovada pelo Igor em 24/12

Objetivo: o bolsão em anéis limpa o fundo até o centro; se ainda ficar material, o CAM avisa em qual operação e onde.

Causa: cada anel encolhe o anterior e o raio do canto encolhe junto. Quando o raio acaba, `Contour.OffsetOutside` recusa o contorno e os anéis param. Atinge todo bolsão de canto arredondado; diminuir o passo não resolve.

Pode mexer: `Operations.cs`, `PocketOptions.cs`, `Contour.cs`, `CamJobValidation.cs` e o que o aviso precisar em `src/CncStudio.Core/Cam`, testes.
Não pode mexer: telas, formato de arquivo, pós, bolsão com ilhas, Zigue-zague e Adaptativo.
Testes autorizados a mudar: regravar `F1.nc` e `F1-unico.nc` (Igor, 24/12: programas de teste e de referência podem ser substituídos enquanto o produto não é distribuído).

Fatias:
1. Anéis até o centro, só quando os de hoje deixam sobra; regravar a F1.
2. Bolsão que se divide: limpar as partes, voltando por cima e descendo onde já foi cortado. De dentro para fora e Espiral só avisam.
3. Aviso em Avisos e no Validar, sem travar o Gerar.

Pronto quando:
1. Na F2, a sobra do bolsão cai de 400 mm³ para zero.
2. Na F1, o 3D depois do BOLSAO ABERTO não mostra a ilha.
3. Bolsão com passo de 100% mostra o aviso em Avisos e no Validar.

Fora: sobra no 3D, resto em canto vivo da parede, desbaste da calota, raio de entrada sugerido.

Como trabalhar: regras do `CLAUDE.md`.
