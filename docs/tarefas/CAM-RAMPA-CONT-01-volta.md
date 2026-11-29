# CAM-RAMPA-CONT-01 — Volta (entrada em rampa no contorno)

Ficha G aprovada pelo Igor (29/11, 05:51; plano aprovado às 05:51). Base: `dev` em `f278a7b`; depois do merge do #241 (`024c059`), o `dev` foi mesclado no ramo (sem reescrever o histórico) e as referências da F1 foram regravadas sobre ele. Commits: a (Core), b (tela), c (F1 e roteiro). Os 8 G-codes de referência e o `F1-lateral.nc` não mudaram. O formato do arquivo é o mesmo (um campo opcional).

## Fatia a: Core
- `ContourParams.RampAngle` (graus; 0 = vertical, como antes). No arquivo vai como `rampa` em `contourParams`, só quando é maior que 0.
- `AppendContour` com rampa, em cada passe:
  - chega ao início do percurso já deslocado na altura do passe anterior (no primeiro, no topo);
  - desce inclinada pelos trechos do percurso, partindo reta ou arco no ponto exato, com hélice nos arcos;
  - em percurso curto, dá mais de uma volta (espiral);
  - completa o percurso e dá uma volta inteira no fundo;
  - sai pelo arco de saída de sempre, sem arco de entrada.
- Bolsão, chanfro e ilhas usam o mesmo `AppendContour` sem rampa: o caminho deles não mudou.
- Com rampa, a ida inicial à altura segura vai direto ao início do percurso, para não sair rápido diagonal.
- Aviso: "Entrada em rampa de N° pelo contorno…". O aviso "desce na vertical" só sai com Entrada = Vertical.
- Erros: rampa com G41/G42; ângulo fora de (0, 45°].
- Testes novos (`CamRampaCont01Tests`, 7): sem mergulho vertical abaixo do passe anterior e sem passar do ângulo; espiral em percurso curto (comprimento = Δz/tan); vertical igual ao de antes; por fora; erros; arquivo; ângulo pendente.

## Fatia b: tela
- Aba Estratégia do contorno: "Entrada" (Vertical / Rampa no contorno). Com rampa aparece "Ângulo da rampa do contorno" (°), que nasce vazio (pendente) até ser digitado. Voltar a "Vertical" zera o ângulo.

## Fatia c: F1
- Operação 9 (CANAL 8) com rampa de 3°. Só ela mudou no `F1.nc` e no `F1-unico.nc`. Antes: `G1 Z-2.` vertical em cada passe. Agora, por exemplo, `G1 Z0.` e depois `X36.01 Z-0.708` … `X14.488 Z-2.` (rampa de 38 mm), seguidas de uma volta inteira em Z−2. Sobre o `dev` com o #241, o `F1.nc` passou de 6066 para 6093 linhas e o `F1-unico.nc` de 6085 para 6112; nada além da operação 9 mudou.
- Roteiro: nova parte G.
- Core 2323 verdes no portão; depois do merge do `dev` com o #241, 2328 verdes; teste mestre intacto; F1 sem rápido no material nem gouge.

## Limites
- A rampa segue o percurso de acabamento; não há rampa separada fora dele.
- Com compensação no comando (G41/G42) só há entrada vertical.
