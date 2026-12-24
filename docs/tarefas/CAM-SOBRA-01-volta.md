## CAM-SOBRA-01: relatório

**Feito:**
- Fatia 1: cálculo da sobra por operação. Conta o material acima da peça, dentro da área da operação e acima do fundo digitado nela. A F2 entrou em `tests/pecas-teste/F2`.
- Fatia 2: o Validar ganhou a parte "Sobra de material" (volume, maior altura e posição por operação) e o campo "Avisar sobra acima de", salvo no trabalho. Vazio, nada é suposto: a sobra aparece como informação e o Validar pede o valor.
- Fatia 3: botão "Ver sobra" no 3D, no lugar de "Peça × bruto", e "Ver no 3D" em cada linha, que leva a câmera até a sobra. Ao desligar, chips e câmera voltam como estavam.
- Fatia 4: a aba Verificação e o selo da árvore dizem "sobra". "Excesso" saiu da tela.

**Resultado na simulação:**

| Peça | Sobra no fim do programa |
|---|---|
| F2 | op. 3 (acabamento da calota): 168 mm³, até 3 mm de altura. Bolsão: sem sobra |
| F1 | op. 10 (acabamento da calota): 552 mm³, até 10 mm. Op. 7: 24 mm³, até 1 mm, na borda do degrau |

- F2 com o mínimo em 0,5 mm: um aviso de sobra. Com 5 mm: vira informação.
- F2: 94,2 cm³ que nenhuma operação usina (furos, canal, o outro bolsão, laterais) não acendem e viram uma linha de informação.

**Arquivos:** `CamLeftover`, `CamLeftoverScene` e `CamJobValidation.Leftover` (novos), `CamStockCompare`, `CamJobValidation`, `CamJob`, `CamJobJson` no Core; `JobView.Leftover` (novo), `JobView`, `MillJobSceneView` no App. Fora da lista da ficha, por necessidade: `LatheJobValidation` e `CamSetupSheet` (estado "informação"), `CamShell` (o "i" e o texto do botão), `CamColors`, `GlSceneView` (enquadrar uma caixa) e um comentário em `AppSettings`.

**Testes:**
- Aprovados: suíte do Core, 3.398 (2 ignorados), com o teste mestre.
- Reprovados: nenhum.
- Não executados: `CncStudio.Step.Tests` (nada mudou em `src/CncStudio.Step`).
- Teste mestre (8 G-codes): verde. Nenhum programa de referência mudou.
- Testes alterados: nenhum. Novo: `CamSobra01Tests`.
- App: compilado e aberto no Linux a 1280 × 720 com a F1 e a F2. Conferidos por foto e por leitura da tela: campo vazio, valor inválido, 0,5 e 5 mm, "Ver no 3D", desligar, desbaste e trabalho antigo sem o campo.

**Diferenças em relação à imagem aprovada:**
- As operações sem sobra saem juntas numa linha só ("Op. 1 e 4: sem sobra medida").
- Sem operação escolhida, a barra do 3D mostra só o "Ver sobra" (fim do programa).
- Com "Ver sobra" desligado, o 3D pinta só o corte além da peça, em vermelho. O âmbar do antigo "excesso" saiu.
- As linhas de sobra também saem na folha de setup, que usa a mesma lista do Validar.

**Limitações e pendências:**
- Não testado no .exe do Windows. Eixo rotativo (só vista de cima) tem teste do texto no Validar, sem foto.
- A medida começa no tamanho da célula (0,31 mm na F1 e na F2). A comparação ignora uma célula ao lado de parede, então o volume junto dela sai um pouco menor que o real.
- Face girada não entra na conta. Trabalho sem peça 3D mostra "Sobra: não conferida".
- Cada sobra vai para a última operação entre as que descem mais fundo ali. Por isso a borda do degrau da F1 sai na op. 7, que não tem limite e vale para a peça toda.

**Como validar:**
1. CAM › Fresa: abrir `tests/pecas-teste/F2/F2.casillas-job` com o banco da F1 e clicar em Validar. Aparece a op. 3 com 168 mm³ e o pedido do mínimo.
2. Digitar 0,5 e Enter: a linha vira aviso.
3. Clicar em "Ver no 3D": anel magenta no pé da parede da calota, resto em cinza.
4. Desligar "Ver sobra": a vista volta como estava.
5. Escolher a op. 2 e ligar "Ver sobra": a sobra do desbaste aparece; na aba Verificação, 4,4 cm³.
