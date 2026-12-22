# ASSIST-BANCO-01: o Assist escolhe as ferramentas do armário

**Tamanho:** M · **Base:** dev 1cc8358 · **Ramo:** `ajuste-ASSIST-BANCO-01` · **Aprovada pelo Igor em 22/12** (ficha e imagens da tela)

## Regras do Igor
- A ferramenta é o F do armário. O T é só a posição no magazine, dada em cada peça.
- O CAM só gera com ferramenta do armário; o Assist não cria ferramenta.

## Fatias
1. **Escolha (Core).** Mesmo armário ativo da fresa que o CAM, só ferramentas em uso. Furo: broca com Ø a menos de 0,05 mm. Bolsão: a maior fresa de topo que cabe. Contorno: a maior até Ø12; se só houver maiores, a menor delas. Avanço com os dentes do cadastro. Cadastro incompleto ou sem ferramenta: a operação fica fora e o plano diz o que cadastrar. Fresa: corte calculado pelo material, com o cadastro ao lado. Broca: corte do cadastro; calculado, com aviso, só no que faltar.
2. **T por peça (Core).** Sugere o T que o F já usa no trabalho ou o menor livre. Dois F no mesmo T bloqueiam, contando o trabalho. Ajuste de rotação por F.
3. **Tela.** Sugerir e Revisar conforme as imagens aprovadas; "Espessura do bruto" abre vazia.
4. **Conferência e relatório.** Placa DXF com o armário da F1, fotos 1280×720, `docs/produtos/assist.md` e Volta.

## Testes existentes que podem mudar (autorizados na ficha)
AssistPlannerTests, PlanToolOriginTests, PlanStampTests, PlanReviewTests, PlanMissingTests, PlanRpmTests; ContourAuditTests, StepPlanSourceTests e CamJobOriginTests só na montagem das ferramentas.

## Não mexer
Formato do banco e do trabalho, torno, Code, os 8 G-codes de referência.

## Pronto quando (.exe)
1. Armário da F1 e placa DXF com furos Ø9: toda operação mostra um F do armário.
2. Furo Ø7 fica fora e a tela pede uma broca Ø7.
3. O mesmo T em duas ferramentas bloqueia o Aplicar, com o motivo.
4. Depois de aplicar e preencher a Preparação, o CAM gera sem pedir ferramenta do armário.
5. A espessura abre vazia num trabalho sem bruto.

## Fora do escopo
Dados de furação e ponta passante, plano do STEP da F1, orçamento, fixação e torno.
