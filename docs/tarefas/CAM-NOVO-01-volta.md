## CAM-NOVO-01: relatório
**Feito:**
- Novo e Abrir do CAM (fresa e torno, pela faixa e pela tela Início, inclusive Recentes) só perguntam quando o trabalho mudou desde o último abrir, salvar ou novo. A janela é a mesma do Code: "Salvar", "Não salvar", "Cancelar". Salvar abre o seletor e só segue se o arquivo foi gravado; Cancelar (ou fechar a janela) mantém o trabalho.
- Saiu o "clique em Novo de novo em até 6 s" (DESK-01).
- Sair do app com trabalho do CAM mexido: o nome entra na pergunta que já existia para os programas do Code (`trabalho do CAM "<nome>"`).
- "Alterado" = texto do `.casillas-job` atual diferente do guardado no último abrir/salvar/novo (classe nova `JobSavedText` no Core). Nada novo no arquivo.

**Arquivos:** src/CncStudio.Core/Cam/JobSavedText.cs (novo), src/CncStudio.App/Modules/JobView.axaml.cs, src/CncStudio.App/Modules/LatheJobView.axaml.cs, src/CncStudio.App/Modules/CamView.axaml.cs, src/CncStudio.App/MainWindow.axaml.cs, tests/CncStudio.Core.Tests/CamNovo01Tests.cs (novo), docs/tarefas/CAM-DESK-01-plano.md, docs/tarefas/CAM-NOVO-01.md

**Testes:**
- Aprovados: suíte do Core inteira uma vez no portão (2485 aprovados, 2 pulados), com o teste mestre e as peças F1/T1 dentro. Novos: `CamNovo01Tests` (6), incluindo F1 e T1 abertos e regravados sem virar "alterado".
- Reprovados: nenhum
- Não executados: tests/CncStudio.Step.Tests (o STEP não mudou).
- Teste mestre (8 G-codes): verde (dentro da suíte).
- Testes alterados: nenhum.
- Imagem de referência da janela aprovada pelo Igor no fio do projeto em 09/12.
- Builds: solução inteira em Release sem erro e sem aviso.
- Conferido sem tela (Avalonia headless, 1280×720, script fora do repo): ao abrir o app, fresa e torno sem alteração; F1 e T1 abertos pela tela Início sem alteração; nome mexido conta como alteração e entra na lista de sair; Novo com alteração abre a janela; Cancelar mantém o trabalho; Não salvar limpa; Novo de novo sem mexer não pergunta.

**Limitações e pendências:**
- Não conferido no .exe do Windows: o seletor real de salvar (cancelar o seletor deve manter o trabalho) e a janela sobre o 3D.
- Trabalho com peça STEP: se a leitura do STEP em segundo plano mudar algo no trabalho depois de abrir, o trabalho pode aparecer como alterado. Conferir com uma peça STEP no .exe.
- A janela de sair continua com "Sair sem salvar" / "Cancelar" (como era para o Code); não salva o trabalho do CAM por ela.

**Como validar:**
1. CAM > Início > abrir a F1 (samples/pecas-teste). Clicar Novo: limpa direto, sem pergunta.
2. Abrir a F1 de novo, trocar o nome do trabalho, clicar Novo: aparece a janela. Cancelar: nada muda. Novo > Não salvar: limpa.
3. Abrir a T1 (torno), apagar uma operação, clicar Abrir: aparece "Salvar antes de abrir outro trabalho?". Salvar > cancelar o seletor: continua na T1 mexida.
4. Com a T1 mexida, fechar o app: a pergunta lista `trabalho do CAM "..."`.
