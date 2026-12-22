# Ficha ASSIST-FURO-01: ponta da broca no furo passante
Tamanho: G · Base: origin/dev em 441cfb0 · Ramo: ajuste-ASSIST-FURO-01
Objetivo: no plano do Assist, o furo passante sai com o Ø cheio do outro lado da peça.
Pode mexer: `src/CncStudio.Core/Assist/`, a tela do plano em `AssistView*`, os testes listados e `docs/produtos/assist.md`.
Não pode mexer: gerador do CAM, pós, formato de arquivo e banco de ferramentas.
Testes autorizados a mudar (Igor, 22/12): `PlanReachTests` (a falta do Ø8 passa de 10 para 12,4 mm), `AssistStepF1Tests`, `PlanReviewTests`, `PlanMissingTests`, `PlanMagazineTests`, `PlanRpmTests` e `CamJobOriginTests` (informar a saída). Os 8 G-codes e o programa da F1 não mudam. Se outro teste precisar mudar, parar e perguntar.

Como fica:
- STEP: passante é o furo que chega ao fundo da peça. DXF: profundidade digitada igual à espessura; menor é cego; maior fica como digitada.
- Ponta calculada pelo Ø e pelo ângulo da broca no armário. Saída digitada, sem valor suposto. Furo cego não muda.

Fatias:
- S1: plano reconhece o passante e confere o comprimento de corte com a ponta.
- S2: um campo "Saída dos furos passantes" na tela Revisar, para todos os furos; sem ele o Aplicar fica bloqueado. Imagem aprovada antes.
- S3: F1 em STEP com saída de 1 mm, gerada e simulada.

Pronto quando:
1. Na F1 com saída de 1 mm, os 4 furos Ø9 vão a Z−43,704 e os Ø6,8 cegos ficam em Z−15.
2. Sem a saída, o Aplicar fica bloqueado e a tela diz o que falta.
3. Broca curta para a profundidade mais a ponta e a saída é recusada, com os milímetros que faltam.
4. Em DXF, furo menos fundo que a espessura gera o mesmo G-code de antes.

Decisões já tomadas (Igor, 22/12): um campo de saída para todos os furos passantes.

Fora desta ficha: ponta em furo cego, furo grande com fresa em hélice e furo dentro de bolsão que começa a furar do topo.

Como trabalhar: regras do CLAUDE.md. PR em rascunho para o `dev`, sem merge, sem tag e sem workflow à mão.
