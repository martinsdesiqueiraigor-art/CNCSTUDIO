# CAM-RESTO-01 — Volta (desbaste de resto)

Ficha G, imagem aprovada pelo Igor (28/11, 18:09, artboard `CAM-Resto`), plano da fatia a aprovado (28/11, 18:12). Referência: Fusion e Mastercam, Rest machining "from previous operations".

## Fatia a: Core (`b3a42a0`)
- `PocketParams` ganhou `Rest` (corta só o resto), `RestThin` ("Ignorar resto mais fino que", mm) e `RestMaterial` (bruto antes da operação; calculado, fora do arquivo).
- `RestStock` (novo): cópia da grade de alturas do bruto no referencial do trabalho. Fora do bruto e nas células vazias (cilindro, tubo) não há material.
- Motor do adaptativo, em cada Z: corta só onde ainda há material acima de z + `RestThin`; o resto que some numa abertura de raio `RestThin`/2 fica; o que fica é alargado pela célula do bruto e da grade (a ferramenta nunca desce sobre um resto que a grade não viu). Nível sem resto é pulado.
- Entrada: desce no ar sobre o que já está limpo, como na borda aberta. Sem lado limpo, pede a hélice ("um resto não tem lado limpo…").
- Volta na parede só nos trechos com resto; cada trecho começa e acaba num ponto limpo.
- Em ordem: o trabalho com desbaste de resto gera e simula as operações em sequência (`CamStockTimeline`, como o "começar no material"; `CamJobBuilder.InOrder`). O resto usa o bruto depois da última operação com estado.
- Não gera (erro na operação, código não sai): sem bruto por operação ("resto indisponível" + motivo), bruto em voxel, ferramenta anterior de forma desconhecida no banco. Sozinho, fora do trabalho: `RestUnavailable`.
- Avisos: "resto em N região(ões), V cm³" e "o resto vem da simulação do bruto (célula …); confira na simulação". Nome da operação: "Desbaste de resto".
- `CamJobInfo`: campo `Ignorar resto mais fino que` (conta só no resto), `WithRest` (ligar deixa o campo vazio). Resto com estratégia que não é Adaptativo: erro.
- Arquivo: `pocketParams.rest` e `restThin`, só no resto (sem versão nova, pela regra de 28/11).

## Fatia b: tela (este commit), plano aprovado (28/11, 18:26)
- Operações ▾ e menu da face (fundo plano): "Desbaste de resto" (`CamPalette.RestId`, `AsRest`): adaptativo com resto, entrada pelo limpo, carga e "ignorar resto mais fino que" vazios (●).
- Aba Estratégia, seção "Desbaste de resto": "Material a cortar: Bruto inteiro / Resto das anteriores", "Ignorar resto mais fino que" com explicação, entrada "Pelo limpo / Hélice / Pré-furo". Desligar o resto volta ao adaptativo com hélice (vazia se sem valor); trocar a estratégia tira o resto (`CamJobInfo.WithRest`, `CamPalette.WithStrategy`).
- A tela calcula o bruto em ordem também com resto (`UsesStockStart` = `CamJobBuilder.InOrder`): o G-code sai do bruto calculado; Enviar e Copiar esperam o cálculo.
- Selo na árvore: "resto" (gera), "resto…" (calculando), "● sobra" (falta o campo), "sem resto" (erro, com o motivo).
- Console: "resto em N regiões" como Info (`AvisosConsole.SetWarnings` ganhou a lista de Info); "o resto vem da simulação" como Conferir.

## Testes
- Novo `CamResto01Tests` (7): no retângulo 60 × 40 depois da Ø20, a Ø6 só corta perto dos 4 cantos e anda menos de 1/5 do adaptativo inteiro; toda descida em avanço cai onde o bruto já está no nível; "mais fino que 1" deixa os 0,6 da parede (4 regiões) e "0,3" junta a parede (1 região); sem forma no banco ou sem bruto, erro; sem operação antes, pede a hélice e nunca invade a parede; campo vazio e arquivo; item do menu nasce pelo limpo com campos vazios.
- Nenhum teste existente mudou. Core: **2288 verdes**, 8 G-codes intactos. App compila sem avisos.
- Tela vista no Xvfb (1300 × 820, vista 2D; o 3D não desenha aqui): trabalho com adaptativo T1 Ø20 e resto T2 Ø6 no bloco 70 × 50; a T2 só nos 4 cantos; selos "resto" e "bruto ✓"; console com Info e Conferir; aba Estratégia com a seção nova.

## O que o Igor confere no .exe
1. BOLTED_FLANGE (ou bolsão com cantos): Desbaste adaptativo T1 Ø20, depois Operações ▾ → Desbaste de resto com ferramenta menor. A T2 só onde sobrou; não refaz o bolsão.
2. Campo "Ignorar resto mais fino que" vazio → ● e código não sai; com valor, gera; console com Info e Conferir.
3. Bruto por operação com bruto STEP, 3+2 ou ferramenta anterior sem forma no banco: "sem resto" com o motivo. Mudar a ordem recalcula.

## Limites
- Resto mais fino que a célula do bruto simulado pode não aparecer (verificação, nunca garantia).
- Só grade de alturas: 3+2, eixo rotativo e bruto STEP não têm resto.
- Enquanto o bruto calcula, a barra mostra por um instante "resto indisponível" (o programa provisório sai sem o bruto).
- Nada em máquina.
