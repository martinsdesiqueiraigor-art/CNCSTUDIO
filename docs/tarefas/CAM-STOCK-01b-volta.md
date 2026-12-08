# CAM-STOCK-01b — Volta (bruto inteiro guardado antes de simular)

Ficha P (Igor, 28/11: "Sim").

## Causa e correção
- `CamStockTimeline` tirava o instantâneo do bruto inteiro no construtor, que roda depois de simular todas as operações: `ShowAfter(-1)` mostrava o fim do programa (achado na CAM-STOCK-02).
- Agora `Compute` tira os instantâneos da grade e dos voxels antes de simular e os passa ao construtor (parâmetros novos, opcionais). O outro construtor (sem bruto) não muda.
- App: só o comentário do contorno em `JobView.Stock.cs`. O "Bruto inteiro" continua desenhando o sólido do bruto, que já era o certo.

## Testes
- 2 novos em `CamStockTimelineTests`: grade (depois de `ShowAfter(-1)`, toda célula com material volta ao topo e a soma é maior que a do fim) e voxels (volume igual ao `InitialVolume` e maior que o do fim). Os dois falham sem a correção.
- Nenhum teste existente mudou. Core: **2266 verdes**, 8 G-codes intactos. App compila sem avisos.

## O que o Igor confere no .exe
Nada muda à vista. O "Bruto inteiro" sob o 3D continua mostrando o bruto inteiro.
