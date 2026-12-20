# Ficha DESK-CICLOS-01: ajuda de ciclos no Code desktop (gaveta à direita)
Tamanho: M · Modelo: Opus
Base: origin/dev em f627296 · Ramo: claude/desk-ciclos-01
Objetivo: o .exe ganha uma gaveta de 440 px à direita **só com ciclos** do torno Fanuc (sem cabeçalho e sem aproximação), com o editor sempre visível.
Ler: @src/CncStudio.Core/Editing/LatheCycleTemplates.cs, @src/CncStudio.Web/CycleDrawing.cs, @docs/tarefas/DESK-NOVO-01.md (seção "Cuidados")
Pode mexer: src/CncStudio.App (MainWindow, barra do editor, AppSettings, pasta nova Cycles/), src/CncStudio.App/CncStudio.App.csproj (link do CycleDrawing do web), Core `LatheCycleTemplates.Build` (opção nova, padrão igual a hoje) e `CycleRead` (propriedades novas), teste novo `DeskCiclos01Tests`
Não pode mexer: o web (continua com os 3 passos), arquivos protegidos
Testes autorizados a mudar: nenhum (só teste novo)
Referência: os 2 prints do Igor de 20/12 (Assistente de Ciclos · Fanuc: abas Desbaste/Canal/Rosca/Furo/Facear, chips dos ciclos, desenho, campos com unidade, "Código gerado", botão laranja "Inserir ciclo no código"). Os prints são só layout; fórmulas e formato são os do Core.
Decisão do Igor (20/12): "Quero gaveta a direita, mas somente ciclos. Na code web tem cabeçalho, aproximação e ciclo, muito complicado."

Pronto quando (o Igor no .exe):
1. Com o T1 aberto, botão "Ciclo" na barra do editor (ou F9) abre a gaveta à direita; o editor continua visível.
2. Cursor no G71 das linhas 31-32 do T1: a gaveta abre nesse ciclo com os valores lidos e o botão diz "Atualizar no programa"; trocar U de 2 para 1.5 troca só as 2 linhas do ciclo (Ctrl+Z volta).
3. Cursor fora de ciclo: escolher a aba e o ciclo, preencher e "Inserir ciclo no código" põe só as linhas do ciclo depois da linha do cursor.
4. Fechar (✕ ou Esc) volta ao gráfico; os últimos valores de cada ciclo voltam na próxima vez (config.json).

## Fatias
- **S1 Core.** `LatheCycleTemplates.Build(..., cycleOnly: true)`: confere só os campos do ciclo e escreve só as linhas dele (sem T, rotação, G00 de aproximação nem recuo); appX/appZ, se lidos do programa, servem só aos avisos. `CycleRead.CycleFirstLine/CycleLastLine`: as linhas só do ciclo (para "Atualizar"). Padrão igual ao de hoje (web sem mudança). Teste novo `DeskCiclos01Tests`.
- **S2 Gaveta.** `Cycles/CycleDrawer` no App: título "Assistente de Ciclos · Fanuc" e ✕; abas Desbaste (G71, G72, G73, G70, G90), Canal (G75), Rosca (G76, G92), Furo (G74), Facear (G94); chips dos ciclos da aba; desenho do web (`CycleDrawing`, por link); campos do ciclo em 2 colunas com a unidade dentro (P e Q em µm, como o Fanuc); "Código gerado" com os avisos; botão laranja. Perfil do G71/G72/G73 só por P e Q (as linhas do perfil ficam no programa).
- **S3 Ligação ao editor.** Botão "Ciclo" entre Desfazer e Setup, F9, Esc fecha. Cursor num ciclo: valores lidos e "Atualizar no programa" (troca só as linhas do ciclo). Fora: últimos valores (`CycleValues` no config.json; G70 pega P/Q do último G71/G72/G73 antes do cursor) e "Inserir ciclo no código" depois do cursor. Com Setup aberto, a gaveta não abre. Com MCS, Siemens ou máquina de fresa: só a frase "A ajuda de ciclos existe por enquanto para torno Fanuc."
- **S4 Fotos e Volta.** Fotos 1280×720 do T1 (ficha de torno): G71 lido das linhas 31-32, depois de atualizar, Canal G75. Suíte do Core uma vez. Volta.

## Fora desta ficha (fichas próprias, se o Igor quiser)
- **Ciclos MCS 500** (`:CYC CALL 24 DLONG` com parâmetros nomeados e `LBS SET n`; só 22 reto, 23, 24, 33). Gera G-code novo: G, web e desktop juntos.
- Ciclos de fresa (G81/G83…) e Siemens (CYCLE95…). Canal interno separado do externo (no Fanuc é o mesmo G75).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Ritmo combinado em 20/12: suíte do Core uma vez no fim da ficha; fotos numa rodada só no fim.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste T1 no fim (ficha de torno).
- Volta em `docs/tarefas/DESK-CICLOS-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
