## CAM-PAREDE-01: relatório

**Feito:**
- S1: quando a volta na parede ou em volta da ilha não sai, a operação avisa que sobra material e pede fresa menor no resto. Antes ela era pulada em silêncio.
- S2: canto com o raio da fresa (em facetas do STEP ou em arco) agora faz a volta. O canto ganha 0,01 mm de raio só no cálculo da volta: 0,004 mm de diferença no canto, nada nas paredes retas. É a mesma solução do Assist; `StepCorners.cs` passou de `Assist/` para `Cam/`. Faceta grossa, a mais de 0,06 mm do arco, pode ser forma desenhada: não é trocada e a operação avisa.
- S3: F1 regravada e simulada.

**Resultado na simulação (sobra junto da parede do bolsão):**

| Bolsão | Antes | Agora |
|---|---|---|
| F1, depois do resto com Ø6 (canto R3) | 1.359 mm³, até 1,02 mm | 0 |
| Prova R3 em facetas, Ø6 | 630 mm³, até 0,83 mm | 0 |
| Prova R8 em facetas, Ø16 | 1.169 mm³, até 1,20 mm | 0 |

A F1 inteira segue sem invadir a peça e sem rápido no material.

**Arquivos regravados:**
- `F1.nc`: 45 linhas a mais, a volta na parede nos três níveis do resto do bolsão. Nenhuma linha antiga mudou.
- `F1-unico.nc`: as mesmas 45 linhas. **A ficha só cita o `F1.nc`.** O F1-unico tem a mesma operação e o teste da F1 confere os dois, então foi regravado junto. Confirmar ao aprovar o PR.

**Testes:**
- Suíte completa do Core, em três partes: 2.971 aprovados, 2 ignorados, com o teste mestre (8 G-codes intactos). Rodou antes de juntar o `dev` com a CAM-SUPORTE-01; depois dela rodaram os testes da F1, o teste mestre, os da CAM-SUPORTE-01 e os desta ficha.
- Código de teste existente alterado: nenhum. Novo: `AdaptiveWallTests`.
- Bolsão que já fazia a volta usa o próprio contorno, sem conserto (teste próprio).

**Limitações e pendências:**
- Não testado no .exe do Windows nem com a vista 3D.
- O desbaste do bolsão da F1 com a Ø16 agora mostra o aviso novo. É o esperado: ela não entra no canto R3, e o resto com a Ø6 limpa.
- Contorno que mistura cantos em arco e em facetas só tem os arcos consertados; se a volta não sair, a operação avisa.

**Como validar:**
1. CAM › Fresa: abrir o trabalho da F1 com o banco da F1 e gerar.
2. Simular até a operação 8 (resto do bolsão): a parede do bolsão fica limpa.
3. Na operação 4 (bolsão com a Ø16), conferir o aviso "Sem volta na parede".
