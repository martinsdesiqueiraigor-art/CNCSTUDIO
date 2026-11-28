# CAM-FURO-02 — Volta (furo passante: a ponta passa do fundo)

Ficha M, plano aprovado pelo Igor (28/11, 17:48). Imagem aprovada: artboard `CAM-Furo-Passante`. Referência: Fusion, Drilling › "Drill tip through bottom" + "Break-through depth".

## Fatia a: Core (`1141511`)
- `DrillSpec` ganhou `TipThrough` (ponta passa), `Exit` (saída abaixo do fundo) e `TipAngle`; `TipLength(Ø)` = Ø/2 ÷ tan(ângulo/2).
- Com "ponta passa", o Z do ciclo é fundo − ponta − saída (G81, G82, G83, G73). Macho e mandrilhar recusam com erro. Ângulo fora de 0–180° e saída negativa também.
- Campos novos `Saída abaixo do fundo` e `Ângulo da ponta` só contam com "ponta passa" (`CamJobInfo.Counts`). Ligar "ponta passa" (`CamJobInfo.WithTipThrough`) deixa os dois vazios quando não informados (nada suposto).
- A Furação criada do 3D (clique ou Furação reconhecida) com furo passante (fundo do furo no fundo da peça, a mesma regra do `HoleRecognizer`) nasce em "ponta passa".
- `ToolBankPick.Apply` copia o ângulo da ponta do banco para a Furação.
- Aviso "Furação passante: a ponta passa N mm abaixo do fundo (ponta + saída). Conferir a mesa e o calço por baixo."
- Arquivo: `drill.through`, `drill.exit`, `drill.tipAngle` (só com "ponta passa"; sem versão nova, pela regra de 28/11).

## Fatia b: tela (este commit)
- Aba Alturas, seção "Fundo": "Ponta da broca: Ponta no fundo / Ponta passa (passante)"; com "ponta passa", os campos "Saída abaixo do fundo" e "Ângulo da ponta" e uma linha com a ponta e o Z final.
- Selo na árvore: "passa N" (azul) ou "● saída" (amarelo, falta a saída).
- O aviso da Furação passante vai ao console como Conferir.

## Testes
- Novo `CamFuro02Tests` (6): furo passante do 3D nasce com "ponta passa" e campos vazios, o cego não; Ø9 de 118° com saída 1 fura até Z−15,704 e "ponta no fundo" continua em Z−12; ligar sem os valores trava o Gerar e desligar libera; macho recusa; ângulo vem do banco; salvar e abrir guarda e gera igual.
- Nenhum teste existente mudou. Core: **2275 verdes**, 8 G-codes intactos. App compila sem avisos. Tela não vista neste ambiente (o 3D não desenha aqui).

## O que o Igor confere no .exe
1. BOLTED_FLANGE: Furação reconhecida do 6 × Ø9 nasce em "Ponta passa" com "● saída" na árvore.
2. Com a T4 do banco (ângulo 118°) e saída 1: o Código NC fura até Z = fundo − 3,704; console com o Conferir.
3. "Ponta no fundo" volta ao G-code de antes.

## Limites
- O ângulo do banco é copiado ao escolher a ferramenta; mudar o banco depois não atualiza a operação (como o Ø).
- Nada em máquina.
