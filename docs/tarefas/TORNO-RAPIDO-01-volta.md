# TORNO-RAPIDO-01 — Volta (rápidos do torno: ponto seguro fora da barra)

Ficha P (Igor, 28/11: "Sim").

## Varredura
- Torneamento, faceamento, furação, rosca, canais e sangramento saem para o ponto seguro (Ø e Z da troca), andam por fora e entram reto. As diagonais em rápido são aproximações no ar, à frente da face ou fora do Ø, como no Fusion. Nenhum percurso mudou.
- **Furo encontrado:** nada conferia o ponto seguro digitado contra a barra.
  - O canal externo e o sangramento andam em Z no Ø seguro até o Z do corte (`G00 X80. Z-20.1` no `torno-eixo`). Barra Ø100 com o Ø80 padrão = a ferramenta atravessa a barra em rápido.
  - O canal de face anda no raio no Z seguro.

## O que mudou
- `LatheSafePoint.Problem` (novo, em `LatheJob.cs`), chamado antes de gerar cada operação. Erro na operação, e o código não sai:
  - canal externo e sangramento: Ø seguro menor que a superfície + 2 × folga, ou não maior que o Ø do bruto conhecido (o do trabalho ou o digitado no torneamento externo e no faceamento);
  - canal de face: Z seguro menor que a face + folga;
  - qualquer operação: Z seguro não à frente da face do bruto conhecida (a do trabalho ou a maior do faceamento).
- Sem dado conhecido, a conferência daquele item não é feita (nada suposto).
- G-code das operações válidas igual; `torno-eixo.nc` intacto.

## Testes
- Novo `TornoRapido01Tests` (6): canal externo dentro da superfície; sangramento dentro da barra; bruto Ø100 com Ø seguro 80 (e 110 passa); Z seguro atrás da face; canal de face com Z seguro dentro do material; trabalho de referência segue gerando.
- Nenhum teste existente mudou. Core: **2270 verdes**, 8 G-codes intactos. App compila sem avisos.

## O que o Igor confere no .exe
1. Torno com bruto Ø100 e canal externo com Ø seguro 80: a operação mostra o erro e o código não sai.
2. Com Ø seguro 110, gera.

## Limites
- A conferência usa o bruto digitado, não a barra já usinada. Nada em máquina.
