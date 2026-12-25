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

**Limitações e pendências:**
- Não testado no .exe do Windows nem com o arquivo STEP da Bolted Flange.
- O CAM só gera o degrau depois que as sobras do bruto forem digitadas.
- A escolha é só por geometria: não avalia potência, rigidez nem fixação.
- Fresa que corta menos que a altura do degrau serve se o balanço passar da altura; o plano avisa para conferir o corpo.
- Mandrilhar não existe no CAM da fresa.
- Armário geral, banco por peça e estratégias por operação: imagem primeiro, código depois do OK.

**Como validar:**
1. Trabalho novo de fresa com a Bolted Flange e o banco "F1 aluminio".
2. Assist: material, Sugerir. Devem aparecer Degrau, furos Ø9, furo Ø24 e contorno, sem fresa Ø2.
3. Revisar, aplicar, digitar as sobras do bruto no Trabalho, gerar e simular.
