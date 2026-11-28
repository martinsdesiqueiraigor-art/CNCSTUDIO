# CAM-RAPIDO-02 — Volta (rápidos sempre retos; 3+2 volta os eixos a 0°)

Ficha G, plano aprovado pelo Igor (28/11). Duas fatias, um commit cada.

## Fatia a: rápido sobe reto, anda e desce reto (`8d7594e`)
- `Cam/CamRapids.cs` (novo): rápido sem eixo rotativo que anda em X/Y e muda Z no mesmo movimento vira dois. Se sobe, primeiro sobe reto e depois anda; se desce, primeiro anda na altura em que está e depois desce reto.
- Aplicada a toda operação de fresa logo depois de gerar o percurso, antes de levar à face girada (`CamJob`). O texto no cilindro fica fora.
- Efeito: Bolsão com entrada em hélice ou pré-furo (todas as estratégias) deixava de andar na altura segura e descia andando até a aproximação; agora anda em Z segura e desce reto.
- `PocketIslands` usa a mesma regra (o `RetractBeforeTravel` da CAM-ILHAS-01 saiu).
- Referência: Fusion (retract/clearance height: sobe, anda, desce).

## Fatia b: 3+2, operação sem giro depois de face girada (`f3ef2ad`)
- Defeito: no `fresa-3mais2`, o Bolsão e o Contorno que vêm depois do "Contorno [A90 C45]" saíam com a mesa ainda girada (o eixo só voltava a 0° no fim do programa).
- Agora o pós leva os eixos a 0° antes da operação sem giro, na altura segura em que a ferramenta está (o último eixo usado primeiro), com o mesmo comentário do fim do programa. A face girada seguinte gira de novo sozinha.
- `CamPost.UnwindsBefore` diz quais operações e eixos; cada eixo que volta dá um aviso Conferir ("NÃO VERIFICADO EM MÁQUINA: rode primeiro no ar").
- Se o perfil não deixa o eixo voltar a 0° (sem eixo no perfil ou 0° fora do curso), vira erro e o código não sai.

## Testes
- Novo `CamRapidos02Tests` (70 casos): Bolsão em 5 estratégias × 5 entradas × com e sem ilhas (com furo para o pré-furo); Contorno nos 3 lados, com e sem compensação; adaptativo de borda aberta; a regra em si; os 7 trabalhos de referência de fresa; 3+2 (linhas novas, aviso, erro com curso sem 0°, programa sem giro igual). Sem a fatia a, 7 casos falham.
- **G-code de referência alterado (autorizado pelo Igor, 28/11):** `fresa-3mais2.nc`, 6 linhas a mais:
  - antes do Bolsão: `(EIXO A A ZERO - NAO VERIFICADO EM MAQUINA)`, `G0 A0.`, `(EIXO C A ZERO - NAO VERIFICADO EM MAQUINA)`, `G0 C0.`
  - na Furação [A90 C45], depois do `M8`: `G0 C45.`, `G0 A90.`
- Os outros 7 G-codes de referência ficaram idênticos. Nenhum outro teste existente mudou.
- Core: **2264 verdes**. App compila sem avisos.

## O que o Igor confere no .exe
1. Bolsão com entrada em hélice: no Código NC, a ferramenta anda na altura segura até o ponto da hélice e desce reto até a aproximação.
2. Trabalho 3+2 (como o `fresa-3mais2`): antes da operação de topo aparecem `G0 A0.` e `G0 C0.`, e a simulação do Code corta o Bolsão com a peça na posição de topo.
3. Console: um aviso Conferir por eixo que volta a 0°.

## Limites
- O eixo volta a 0° na altura segura da operação anterior, a mesma altura em que ele gira ao entrar na face. Nada testado em máquina.
- Rápidos do torno não foram revistos.
