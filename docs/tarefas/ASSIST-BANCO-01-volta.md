## ASSIST-BANCO-01: relatório

**Feito:**
- S1: o plano usa só ferramentas em uso do armário ativo da fresa, o mesmo do CAM. Broca para furo, fresa de topo para bolsão e contorno. Avanço com os dentes do cadastro. Broca com rotação e avanço do cadastro; o que faltar é calculado, com aviso. Sem ferramenta ou com cadastro incompleto, a operação fica fora e o plano diz o que cadastrar. Armário vazio: sem plano, com a explicação.
- S2: T sugerido por peça (o que o F já usa no trabalho, senão o menor livre). Dois F no mesmo T bloqueiam o Aplicar, contando as operações ligadas do trabalho. Ajuste de rotação por F.
- S3: telas Sugerir e Revisar pelas imagens aprovadas. "Espessura do bruto" abre vazia.
- S4: conferência com placa DXF (4 furos Ø9, 1 furo Ø7, bolsão) e o armário da F1.

**Testes:**
- Suíte completa do Core: 2.932 aprovados, 2 ignorados, com o teste mestre (8 G-codes intactos). Build do App.
- Placa no App sem tela: Ø9 usa a F3 com 3500 rpm e F350 do cadastro; bolsão e contorno usam a F2; o Ø7 fica fora pedindo a broca; o mesmo T bloqueia; depois de aplicar, com programa nº, G5x e zero postos pelo roteiro do teste, o trabalho gera e nenhuma operação pede ferramenta.
- Alterados, autorizados na ficha: AssistPlannerTests, PlanToolOriginTests (refeito: não há mais ferramenta nova a confirmar), PlanStampTests, PlanReviewTests, PlanMissingTests, PlanRpmTests; ContourAuditTests, StepPlanSourceTests e CamJobOriginTests só nas ferramentas de entrada.
- Novos: PlanCabinetTests, PlanMagazineTests e o apoio PlanBank.

**Fora da lista da ficha:** uma propriedade só de leitura em `JobView.axaml.cs` e outra em `CamView.axaml.cs`, para o Assist ver os T já ocupados no trabalho.

**Limitações e pendências:**
- Não testado no .exe do Windows, com a vista 3D nem com STEP real.
- Fresa sem comprimento de corte ou sem número de dentes não é escolhida: o CAM recusaria a primeira e o avanço da segunda seria suposto.
- O plano não compara a profundidade com o comprimento de corte da ferramenta.
- O corte calculado da fresa pode passar do cadastro (na placa, 15915 contra 12000 rpm): a tela mostra os dois lado a lado.

**Como validar:**
1. CAM › Fresa: banco ativo "F1 aluminio", abrir um DXF de placa com furos Ø9 e um Ø7.
2. Assist › Preparar: a espessura está vazia. Digitar, escolher o material e sugerir: aparecem F3 e F2; o Ø7 fica fora.
3. Revisar: pôr o mesmo T nas duas ferramentas; o Aplicar desliga e o motivo aparece em vermelho.
4. Voltar o T, preencher o resto e aplicar. No CAM, preencher a Preparação e gerar.
