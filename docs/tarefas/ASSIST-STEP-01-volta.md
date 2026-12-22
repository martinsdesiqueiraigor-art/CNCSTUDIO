## ASSIST-STEP-01: relatório

**Feito:**
- S1: o fundo de furo cego não é mais lido como outro bolsão (era a causa de "os contornos 2 e 18 se cruzam"). Só a borda que sobe do fundo vira ilha, com a mesma leitura do CAM. Bolsão aberto e topo de ilha mais baixo ficam fora, com aviso. A operação de bolsão leva a face do 3D, como a criada pelo CAM.
- S2: fresa e broca só entram se o comprimento de corte alcança o fundo; se nenhuma alcança, o plano diz quantos milímetros faltam. A profundidade digitada na revisão também é conferida. Vale para DXF.
- S3: bolsão que os anéis não fazem usa o desbaste adaptativo. A maior fresa que cabe desbasta e a maior que entra no canto faz só o resto. Largura de corte sugerida de 15% do diâmetro. O cálculo roda fora da tela.
- S4: furo dentro de bolsão entra depois dele, se houver broca. Furos do mesmo diâmetro com fundos diferentes têm uma revisão para cada.

**Achado durante a S3:** o canto vem do STEP em facetas, e com a Ø6 no canto R3 o CAM pulava a volta na parede: sobrava uma casca de até 0,8 mm. O Assist agora refaz o canto como arco com 0,01 mm a mais de raio (0,004 mm de diferença no canto). Na simulação, a sobra na parede foi a zero. Bolsão criado direto no CAM pelo 3D não foi alterado nem conferido quanto a isso.

**Testes:**
- Suíte completa do Core, em três partes, já com o PR 343: 2.963 aprovados, 2 ignorados, com o teste mestre (8 G-codes intactos). Build do App. Depois dela só mudaram um texto da tela e documentos.
- F1.step aberta no App sem tela, com o armário da F1: 10 operações no plano, aplicadas no CAM; com programa nº, G5x, zero e bruto postos pelo roteiro do teste, gera sem erro, sem ferramenta fora do armário e sem rápido no material.
- Alterados: nenhum. Novos: AssistStepF1Tests, AssistStepF1PlanTests, PlanReachTests e PlanPocketTests.

**Fora da lista da ficha:** em `JobView.Geometry.cs`, uma linha que ajusta os índices dos contornos ao aplicar o plano do STEP.

**Fica fora do plano da F1, com aviso:** furo Ø20 (não há broca no armário), rebaixo Ø40 com a calota, bolsão aberto, degrau da base e os 2 furos laterais.

**Limitações e pendências:**
- Não testado no .exe do Windows nem com a vista 3D.
- Sugerir o plano da F1 leva cerca de 5 s.
- O bolsão com resto só gera depois de definir o bruto no Trabalho.
- O furo dentro de bolsão começa a furar do topo da peça: os primeiros milímetros são no ar.
- O furo passante ainda não soma a ponta da broca (ASSIST-FURO-01).
- O corte calculado da fresa pode passar do cadastro (Ø6: 15915 contra 12000 rpm); a tela mostra os dois.

**Como validar:**
1. CAM › Fresa: banco ativo "F1 aluminio", abrir `F1.step` como peça.
2. Assist › Preparar: escolher "Peça STEP do Trabalho" e o material; em Sugerir, aparecem as 10 operações, com "Bolsão 3" em desbaste (F1) e resto (F2).
3. Revisar: preencher as alturas e a fixação e aplicar.
4. No CAM, preencher a Preparação com o bruto, gerar e simular.
