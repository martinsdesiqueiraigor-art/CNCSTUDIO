# Ficha ASSIST-STEP-01: Assist planeja a F1 a partir do STEP
Tamanho: G · Base: origin/dev em 0449779 · Ramo: ajuste-ASSIST-STEP-01
Objetivo: o Assist lê a F1 em STEP e entrega um plano que o CAM gera, só com ferramentas do armário.
Pode mexer: `src/CncStudio.Core/Assist/`, a tela do plano em `src/CncStudio.App/Modules/AssistView*`, testes novos do Assist e `docs/produtos/assist.md`.
Não pode mexer: gerador do CAM, pós, formato de arquivo, banco de ferramentas e arquivos protegidos.
Testes autorizados a mudar: nenhum.

Fatias:
- S1: leitura do STEP. Fundo de furo cego não vira bolsão; só a borda que sobe vira ilha; bolsão aberto fica fora, com aviso.
- S2: fresa e broca só entram se o comprimento de corte alcança a profundidade (DXF e STEP).
- S3: bolsão com canto pequeno e canal pelo desbaste adaptativo. Bolsão que já funcionava continua igual.
- S4: furo dentro de bolsão entra depois dele; conferência da F1 inteira.

Pronto quando (o Igor no .exe):
1. Abrir a F1 em STEP e sugerir mostra furos Ø6,8 e Ø9, canal, bolsão e contorno.
2. Cada parte que ficou fora aparece com o motivo.
3. Aplicar no CAM gera o programa sem erro, só com ferramentas do armário.
4. Em DXF, o plano só muda quando a ferramenta era curta demais ou o bolsão ficava fora por causa do canto.

Decisões já tomadas (Igor, 22/12): bolsão com duas fresas, a Ø16 desbasta e a Ø6 limpa o resto. Largura de corte sugerida: 15% do diâmetro.

Fora desta ficha: bolsão aberto, 3D da calota, degrau da base, furo grande com fresa em hélice e sobra da ponta da broca em furo passante (ASSIST-FURO-01).

Como trabalhar: regras do CLAUDE.md. PR em rascunho para o `dev`, sem merge, sem tag e sem workflow à mão.
