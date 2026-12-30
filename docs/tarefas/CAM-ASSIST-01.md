# Ficha CAM-ASSIST-01: escolher regiões inteiras no 3D do CAM
Tamanho: M · Modelo: Opus 5.6 no plano e na execução
Base: origin/dev depois do PR 412 (conferir o commit no começo) · Ramo: ajuste-CAM-ASSIST-01 · Pasta: C:\Projetos\_worktrees\CAM-ASSIST-01
Objetivo: um clique na peça escolhe a região inteira, e as cores dizem o que é desta fixação, o que já foi usinado e o que pede outra fixação.
Imagens (aprovadas em 29/12): 1 e 2, só a árvore, o 3D e a legenda. O painel do Assist que aparece nelas é da parte 2.
Ler: `JobView.Part3D.cs` (`OnPartClicked`), `JobView.Regions.cs`, `src/CncStudio.Core/Assist/PlanDone.cs`
Pode mexer: `src/CncStudio.App/Modules/JobView.*` (3D, árvore e regiões), `MillJobSceneView`, `src/CncStudio.Core/Cam3D/PartRegions.cs`, testes novos, documentos da tarefa.
Não pode mexer: percursos, pós, formato do arquivo, módulo Assist, simulação, torno.
Testes autorizados a mudar: nenhum. G-codes de referência: nenhum muda.

## Como é hoje
- O clique no 3D escolhe uma face só (`JobView.Part3D.cs`, `OnPartClicked`). A região inteira só entra pela linha da árvore.
- A escolha tem uma cor. Nada mostra o que já foi usinado nem o que abre por outro lado.
- Trocar de fixação não guarda a escolha.

## Fatias
**S1. Clique na região.** O clique escolhe a região da face. Clicar de novo no mesmo lugar escolhe só a face, para quem cria operação à mão. Ctrl soma e tira, como hoje. Face que não é de região, e aresta, seguem como hoje. Inspecionar, escolher limite e "Pela face" não mudam. A linha da árvore e o 3D mostram a mesma escolha.

**S2. Cores e legenda.** Laranja: escolhida para esta fixação. Verde: já usinada, pela mesma leitura que o Assist usa. Amarelo: abre por outro lado, com o texto na árvore ("abre por baixo"). Cinza: disponível. Quando a leitura não tem certeza, a região fica sem verde e a árvore diz "confira". A legenda fica embaixo, à esquerda.

**S3. Escolha por fixação.** Cada fixação lembra as suas regiões enquanto o trabalho está aberto. Escolher uma amarela é permitido e mostra por que ela pede outra fixação. Gravar a escolha no arquivo fica para a parte 2, que é quem usa a escolha para analisar.

## Pronto quando (o Igor no `.exe`, com a F3)
1. Um clique no Bolsão 1 pinta fundo e paredes de laranja e marca a linha dele. Outro clique no mesmo lugar deixa só a face.
2. Ctrl com Degrau 1 e Degrau 2 deixa os três escolhidos.
3. Na fixação 1, Furo Ø6 e Rebaixo Ø16 nº 1 aparecem em amarelo, com o motivo na árvore.
4. Na fixação 2, virada, o que a fixação 1 usinou aparece em verde.
5. Voltar à fixação 1 mostra a escolha de antes.
6. Criar uma operação à mão pela face escolhida continua funcionando. A tela cabe em 1280 × 720.

Fora desta ficha: painel do Assist, Preparação por fixação, sobremetal geral, tratamento térmico e Revisar.

Decisões já tomadas: as 9 telas, aprovadas em 29/12.
Decisão que o OK desta ficha confirma: o segundo clique no mesmo lugar escolhe só a face.

## As partes seguintes, cada uma com ficha e OK próprios
2. Painel do Assist no CAM: Analisar, aceitar, editar e recusar (telas 1, 2 e 3).
3. Preparação por fixação: bruto, material, morsa, zero e sobremetal geral (telas 4 e 5).
4. Sobremetal na operação, operação editada e operação manual (telas 7 e 8).
5. Tratamento térmico: programa, zero e material próprios (tela 9).
6. Revisar ao lado do CAM (tela 6).

O contorno que para sozinho no mordente também entra com ficha própria.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça de teste: só a F3.
- Volta em `docs/tarefas/CAM-ASSIST-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
