# CAM-RESTO-01 — Volta (desbaste de resto)

Ficha G, imagem aprovada pelo Igor (28/11, 18:09, artboard `CAM-Resto`), plano da fatia a aprovado (28/11, 18:12). Referência: Fusion e Mastercam, Rest machining "from previous operations".

## Fatia a: Core (este commit)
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

## Testes
- Novo `CamResto01Tests` (6): no retângulo 60 × 40 depois da Ø20, a Ø6 só corta perto dos 4 cantos e anda menos de 1/5 do adaptativo inteiro; toda descida em avanço cai onde o bruto já está no nível; "mais fino que 1" deixa os 0,6 da parede (4 regiões) e "0,3" junta a parede (1 região); sem forma no banco ou sem bruto, erro; sem operação antes, pede a hélice e nunca invade a parede; campo vazio e arquivo.
- Nenhum teste existente mudou. Core: **2287 verdes**, 8 G-codes intactos. App compila sem avisos.

## Fatia b (tela, próximo plano)
- Operações ▾ "Desbaste de resto", aba Estratégia "Material a cortar", selo na árvore, avisos no console (Info e Conferir).
- A tela calcula o bruto em ordem só com "começar no material" (`JobView.StartStock.UsesStockStart`): passa a valer também com resto (senão o Gerar da tela dá "resto indisponível").

## Limites
- Resto mais fino que a célula do bruto simulado pode não aparecer (verificação, nunca garantia).
- Só grade de alturas: 3+2, eixo rotativo e bruto STEP não têm resto.
- Nada em máquina.
