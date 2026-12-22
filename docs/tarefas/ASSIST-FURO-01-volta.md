## ASSIST-FURO-01: relatório

**Feito:**
- S1: no plano do Assist, o furo passante desce a ponta da broca e a saída digitada além do fundo, e sai com o Ø cheio do outro lado. No STEP, passante é o furo que chega ao fundo da peça, mesmo com bruto mais alto; no DXF, o de profundidade igual à espessura. Furo cego e furo digitado mais fundo que a peça ficam como estavam.
- S1: a broca só entra se o comprimento de corte alcança a profundidade mais a ponta. Na revisão, a saída também entra na conta.
- S2: campo "Saída dos furos passantes" na tela Revisar, um para todos os furos, sem valor suposto. Sem ele, o Aplicar fica bloqueado e a tela diz o que falta. O campo some quando não há furo passante. Imagem aprovada pelo Igor em 22/12.
- S3: F1 em STEP pelo App sem tela, com saída de 1 mm: os 4 furos Ø9 vão a Z−43,704 (a mesma profundidade do F1.nc) e os 2 Ø6,8 cegos ficam em Z−15. Gera sem erro e sem rápido no material.

**Diferença da ficha:** quem liga "ponta passa" na operação é a revisão, não a sugestão. É na revisão que a profundidade digitada diz se o furo é passante, e assim o teste `AssistPlannerTests`, que não estava autorizado, não precisou mudar.

**Testes:**
- Suíte completa do Core, em três partes: 2.989 aprovados, 2 ignorados, com o teste mestre (8 G-codes intactos). Build do App.
- Novos: `PlanDrillThroughTests` e, em `AssistStepF1Tests`, o teste dos furos da F1.
- Alterados, todos da lista autorizada pelo Igor em 22/12:
  - `PlanReviewTests`, `PlanMissingTests`, `PlanMagazineTests`, `PlanRpmTests` e `CamJobOriginTests`: só informam a saída de 1 mm na chamada.
  - `PlanReachTests`: a falta do furo Ø8 passou de 10 para 12,4 mm.
  - `AssistStepF1Tests`: informa a saída, e a broca Ø20 do exemplo passou de 30 para 36 mm de corte, porque com a ponta de 6 mm a de 30 não alcança mais.

**Limitações e pendências:**
- Não testado no .exe do Windows nem com a vista 3D.
- O Assist não confere a mesa nem o calço por baixo; a tela avisa.
- Furo dentro de bolsão continua começando a furar do topo da peça.

**Como validar:**
1. CAM › Fresa: banco ativo "F1 aluminio", abrir `F1.step` como peça.
2. Assist: escolher "Peça STEP do Trabalho" e o material, sugerir e ir em Revisar.
3. Com as alturas e a fixação preenchidas e a saída vazia, o Aplicar fica bloqueado. Digitar 1 e aplicar.
4. No CAM, gerar: os furos Ø9 mostram Z-43.704.
