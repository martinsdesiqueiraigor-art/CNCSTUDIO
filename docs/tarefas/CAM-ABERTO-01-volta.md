# CAM-ABERTO-01 — Volta (bolsão com borda aberta só num lado)

Ficha G e plano aprovados pelo Igor (29/11, 06:16). Base: ramo do #242 (`ajuste-CAM-RAMPA-CONT-01`), porque os dois mexem nas referências da F1. Este PR leva também os commits do #242 até ele entrar no `dev`. Commits: a (Core), b (tela), c (F1 e roteiro). Os 8 G-codes de referência e o `F1-lateral.nc` não mudaram. O formato do arquivo é o mesmo.

## Fatia a: Core
- **Diferença do plano:** os trechos abertos não são guardados nem tirados da classificação do `MeshFeatures`. Eles são conferidos na malha da peça ao gerar (`PocketOpenSides`): um trecho da borda é aberto quando, 0,3 mm do lado de fora, não há material acima do fundo (três pontos por trecho). Assim o formato do arquivo não muda, e a borda continua sendo recalculada da malha. Precisa da peça 3D aberta no Trabalho; sem ela, a mensagem diz isso.
- Limite: os trechos abertos são empurrados para fora na normal deles até passar o bruto no fundo, já aumentado do raio + 1 mm (`OpenBorderClearance`). O resultado é recortado nesse mesmo bruto aumentado, para os cantos não irem longe. Os trechos com parede continuam limite.
- Segurança: se depois do lado aberto houver material da peça acima do fundo, a operação não gera e diz o motivo.
- Borda toda aberta e bolsão fechado: sem mudança.
- `MixedBorderError` saiu. **Teste alterado (autorizado na ficha):** `CamIslandsAutoTests.Limite_misto_explica` virou `Limite_misto_gera_saindo_pelos_lados_sem_parede` (sem a malha dá a mensagem nova; com ela gera, respeita a parede e sai pelo lado aberto até o bruto + raio + folga).
- `PocketLoopReport`: a borda de fora mista é `PartlyOpenBorder` ("borda parcialmente aberta", laranja). O laço de dentro misto continua "misto".
- Testes novos (`CamAberto01Tests`, 3): lado sem parede até o bruto e paredes respeitadas; material depois do lado aberto = erro; lista de laços.
- Adaptativo: usa o limite estendido, com a entrada escolhida. A entrada por fora pelo lado aberto fica para depois.

## Fatia b: tela
- Árvore e aba Estratégia: "borda parcialmente aberta" em laranja tracejado, com a explicação. O erro de limite misto não aparece mais para a borda de fora.

## Fatia c: F1
- A operação 6 (BOLSAO ABERTO) passa a vir da face do fundo (Z−8) com o filtro Automático, no lugar do contorno desenhado até Y50. O contorno desenhado saiu do trabalho.
- No programa só a operação 6 mudou: o centro da T2 fica de X−2 a X12 e de Y28 a Y48, passando a borda Y40 da peça até o bruto (Y47) + raio + 1 mm. O `F1.nc` passou de 6093 para 6333 linhas.
- Roteiro: nova parte H.
- Core 2331 verdes no portão; teste mestre intacto; F1 sem rápido no material nem gouge.
