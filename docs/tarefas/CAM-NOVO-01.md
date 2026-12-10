# Ficha CAM-NOVO-01: Novo e Abrir do CAM perguntam antes de perder alteração
Tamanho: P · Modelo: Opus
Base: origin/dev em cc6c98a · Ramo: claude/project-thread-ykhajv (nuvem) · Plano: `docs/tarefas/CAM-DESK-01-plano.md`
Objetivo: Novo, Abrir e sair do app (fresa e torno) só perguntam quando o trabalho mudou desde o último abrir/salvar, com Salvar / Não salvar / Cancelar.
Ler: @src/CncStudio.App/Modules/JobView.axaml.cs @src/CncStudio.App/Modules/LatheJobView.axaml.cs @src/CncStudio.App/Modules/CamView.axaml.cs
Pode mexer: `src/CncStudio.App/Modules/` (JobView, LatheJobView, CamView), `src/CncStudio.App/MainWindow.axaml.cs` (só a pergunta ao sair), `src/CncStudio.Core/Cam/` (classe nova pequena de "alterado"), testes novos no Core.
Não pode mexer: formato do `.casillas-job` (nenhum campo novo), G-code.
Testes autorizados a mudar: nenhum.
Pronto quando (o Igor no .exe):
1. Trabalho recém aberto ou salvo: Novo limpa direto, sem pergunta. Abrir troca direto.
2. Trabalho mexido: Novo e Abrir (faixa e tela Início do CAM) mostram a janela da imagem; Salvar abre o salvar e só segue se salvou; Não salvar segue; Cancelar (ou fechar a janela) mantém tudo.
3. Sair do app com trabalho do CAM mexido entra na pergunta que já existe para os programas do Code.
Decisões já tomadas:
- "Alterado" = texto do `.casillas-job` atual (`CamJobJson.ToJson`/`LatheJobJson.ToJson`) diferente do guardado no último abrir/salvar/novo. Sem marca nova na tela nesta ficha.
- Janela = `ConfirmDialog` que o Code já usa, mesmos botões ("Salvar", "Não salvar", "Cancelar"). Sai o "clique de novo em até 6 s".
- Imagens de referência: `/mnt/project-files/cam-novo-01/referencia-novo.png` e `referencia-sair.png` (aprovadas pelo Igor em 09/12).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
