## ASSIST-FRESA-02: relatório

Ordem do Igor em 25/12/2026, depois do teste do Assist com a Bolted Flange: "Corrija os erros, o degrau deve ser usinado".

**Feito:**
- **Degrau:** o degrau em volta de toda a peça entra no plano como bolsão aberto, cortado até o fim do bruto, com a maior fresa que o CAM aceita. Se for mais estreito que a fresa, sai numa volta por fora da parede. Com outra parte da peça mais alta em volta, continua fora, com aviso.
- **Revisar:** "Nada falta" só aparece quando nada ficou fora. Senão, a etapa lista cada parte sem usinagem.
- **Escolha da fresa:** fresa com profundidade acima de 5 vezes o Ø só entra se nenhuma outra faz, e com aviso.
- **Avanço por dente:** o valor do material fica limitado a 0,8% do Ø da fresa, com nota no plano. Vale para todo plano da fresa, também com DXF.
- **Furo grande:** a maior broca entre metade do furo e o Ø menos 1 mm abre, e a fresa desce dentro dela e termina. Sem broca, o plano diz a faixa que falta.
- **Material e bruto:** ao aplicar, o material aparece no Trabalho (campo novo `material` no arquivo, opcional). Sem bruto definido, entram o bloco e a altura informada; as sobras em X e Y ficam vazias para digitar.

**Limites escolhidos por mim, para o Igor confirmar:** 0,8% do Ø, 5 vezes o Ø e 0,5 mm por lado deixado pela broca.

**Testes:**
- Suíte do Core, em três partes: 3.511 aprovados, 0 falhas, 2 já ignorados, com o teste mestre (8 G-codes intactos). Build do App sem erro.
- Novos: `AssistFresa02Tests` (7), com uma flange de mesmas medidas, sem os seis furos Ø9: gera sem erro e sem rápido no material, com degrau e furo limpos na simulação.
- Alterados, porque fixavam o degrau fora do plano:
  - `StepPlanSourceTests`: `Face_do_flange_com_chanfro_...` agora espera o degrau aberto (o nome mudou).
  - `AssistStepF1Tests`: a F1 ganha "Degrau F1 -10" no começo, e os índices andam um. A conferência de contornos deixa de fora os do degrau, como o plano faz.

**Broca por material (ordem do Igor em 25/12: "Criar vc e avanço para aço e inox"):**
- Bibliotecas › Materiais ganha dois campos opcionais: velocidade de corte e avanço da broca, para fresa e torno. Vazios nos itens iniciais.
- A rotação e o avanço do cadastro da broca continuam valendo mais. O que faltar nele vem do material; sem os dois, tudo fica como antes. No torno, a rotação calculada não passa da máxima; furo de centro continua pedindo o cadastro.
- Testes: `AssistDrillDataTests` (2) e um em `LathePlannerTests`, novos; nenhum alterado. Suíte do Core: 3.514 aprovados, 0 falhas, 2 já ignorados. Build do App sem erro; os campos não foram vistos na tela.

**Estratégias e banco da peça (ASSIST-ESTRATEGIA-01; o Igor aprovou as duas imagens em 25/12):**
- **Sugerir:** um cartão por parte da peça, com até três estratégias, a recomendada marcada. Clicar em outra refaz o plano. Degrau: bolsão aberto com a maior fresa, adaptativo, ou bolsão aberto com a fresa do contorno. Furo grande: broca e fresa, só fresa, ou mandrilhar (apagada, não existe no CAM). Furos: centro e broca, ou só broca. Bolsões: anéis ou adaptativo.
- O adaptativo do degrau e do bolsão só é testado quando escolhido, porque a conta é demorada. Se o CAM não gerar, o plano volta para a recomendada, com aviso.
- **Armário geral:** o Assist procura em todos os bancos da fresa, sem repetir ferramenta igual. F repetido com ferramenta diferente ganha outro número só no banco da peça. Bancos criados para peças ficam fora da procura.
- **Revisar:** quadro do banco da peça (T, uso, origem, situação) e do armário geral, com "Pôr no banco da peça". Aplicar cria um banco novo com o nome do Trabalho e o deixa ativo na fresa; se não gravar, nada é aplicado. Nenhum banco existente muda.
- **Furo de centro:** a profundidade é digitada (o STEP não a tem) e precisa passar do fundo do degrau ou bolsão.
- **Broca de banco de outro material:** a regra "vale o cadastro" continua. No mesmo Ø, a broca sem rotação própria vem antes quando o material tem os dados da broca, e rotação 20% acima do material sai com aviso em destaque. Sem os dados da broca no material não há como avisar.
- Diferença das imagens: a tabela das operações e as notas continuam embaixo dos cartões, e o armário mostra as do plano e mais cinco, com "Mostrar todas".
- Testes novos: `AssistEstrategia01Tests` (12, Core) e `AssistEstrategia01ViewTests` (2, App, com clique de verdade). Nenhum existente alterado. Suíte do Core em três partes: 3.526 aprovados, 0 falhas, 2 já ignorados, com o teste mestre.

**Limitações e pendências:**
- Não testado no .exe do Windows nem com o arquivo STEP da Bolted Flange.
- O CAM só gera o degrau depois que as sobras do bruto forem digitadas.
- A escolha é só por geometria: não avalia potência, rigidez nem fixação.
- Fresa que corta menos que a altura do degrau serve se o balanço passar da altura; o plano avisa para conferir o corpo.
- Mandrilhar não existe no CAM da fresa.

**Como validar:**
1. Trabalho novo de fresa com a Bolted Flange e qualquer banco da fresa.
2. Assist: material, Sugerir; trocar uma estratégia e ver o plano mudar. Devem aparecer Degrau, furos Ø9, furo Ø24 e contorno, sem fresa Ø2.
3. Revisar, criar o banco da peça e aplicar, digitar as sobras do bruto no Trabalho, gerar e simular.
