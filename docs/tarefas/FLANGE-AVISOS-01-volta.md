<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoG8udnNSyhoBuoB5swBmtsV)_

# FLANGE-AVISOS-01: aviso falso de G00 e comprimento de corte

Achados do teste da flange no `.exe` (build 687). Pedido do Igor em 23/12, sem ficha.

## O que mudou
- **S1, G00 abaixo de Z0 (Code, .exe e web).** O aviso só olhava o Z e o contorno do bruto. Agora some também quando o G00 passa só por onde os cortes anteriores já tiraram o material. Continua avisando quando:
  - ainda há material no caminho, mesmo que um G00 anterior já tenha batido ali;
  - o programa não diz o bruto, a peça gira, ou a forma da ferramenta não é conhecida (fresa de facear, macho, fresa em V, broca sem ângulo da ponta, só "D10");
  - na diagonal, o caminho "quebrado" (um eixo termina antes do outro) encosta, mesmo com a reta livre;
  - a conferência ficaria pesada demais (programa muito grande).
- **S2, comprimento de corte (CAM fresa).** Aviso quando a parede ao lado da ferramenta é mais alta que o comprimento de corte do armário. Aparece na árvore, dentro da operação, e no Validar. Não trava o programa. A altura é a do material que há em volta naquele momento, não a partir de Z0. Sem o material simulado, o Validar usa a profundidade digitada. Chanfro, macho e mandrilhar ficam fora.

## Conferido
- Flange refeita em teste (bruto Ø120 × 28, Ø16 com 20 mm de corte): os G00 em Z-14 passam por área já rebaixada até Z-16. Antes, 3 avisos; agora, nenhum. Desviando o G00 para dentro do cubo, o aviso volta.
- Na mesma flange: o furo de Z0 a Z-27 avisa "a parede tem 27 mm e a fresa corta 20 mm"; o contorno de Z-16 a Z-27 não avisa. Se nada foi rebaixado antes, ele avisa.
- F1 inteira: nenhum aviso novo.
- App sem tela no Linux, com a flange de teste: Code com 0 avisos; CAM com o aviso na operação 3 e no Validar.
- 20 testes novos em `FlangeAvisos01Tests`. Suíte do Core inteira: 3.353 passaram, 2 pulados (já eram).

## Testes alterados
Nenhum. Os 8 G-codes de referência não mudaram: o programa gerado é o mesmo.

## Não conferido
- O `.exe` no Windows e a flange original (`FLANGE-A.nc` e o trabalho estão só no PC do Igor).
- A web no navegador: usa a mesma conta do Core.
- G00 só em Z (descida reta) continua fora deste aviso, como antes; quem acusa é a simulação.

## Decisões pendentes
Nenhuma. O PR não depende dos PRs 362 e 363; em comum com o 363 há só o arquivo `JobView.Tree.cs`, em outro trecho.
