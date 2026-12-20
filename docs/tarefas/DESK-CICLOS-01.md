# Ficha DESK-CICLOS-01: ajuda de ciclos no Code desktop (gaveta à direita)
Tamanho: M · Modelo: Opus
Base: origin/dev em f627296 · Ramo: claude/desk-ciclos-01
Objetivo: o .exe ganha a mesma ajuda de ciclos do web (torno Fanuc), numa gaveta de 440 px à direita, com o editor sempre visível.
Ler: @src/CncStudio.Web/CyclePanel.cs, @src/CncStudio.Web/MainView.Cycles.cs, @docs/tarefas/DESK-NOVO-01.md (seção "Cuidados")
Pode mexer: src/CncStudio.App (MainWindow, barra do editor, AppSettings, pasta nova Cycles/), src/CncStudio.App/CncStudio.App.csproj (link dos arquivos do web), src/CncStudio.Web/CyclePanel.cs e CycleDrawing.cs só se precisar de um gancho pequeno (o web tem que continuar igual)
Não pode mexer: Core (LatheCycleTemplates e LatheCycleReader ficam como estão), arquivos protegidos
Testes autorizados a mudar: nenhum
Referência aprovada: project files desk-telas-02/04-ajuda-de-ciclos.png

Pronto quando (o Igor no .exe):
1. Com o T1 aberto, botão "Ciclo" na barra do editor abre a gaveta à direita; o editor continua visível e o gráfico fica atrás.
2. Cursor num G71 já escrito (ex.: linhas 31-32 do T1): a gaveta abre nesse ciclo com os valores lidos e o botão diz "Atualizar no programa"; trocar U de 2 para 1.5 e atualizar troca só aquelas linhas (Ctrl+Z volta).
3. Cursor fora de ciclo: lista G71, G72, G73, G70, G90, G94, G76, G92 com filtros; escolher, preencher e "Inserir no programa" põe o bloco depois da linha do cursor.
4. Fechar (✕ ou Esc) volta ao gráfico; os últimos valores de cada ciclo voltam na próxima vez (guardados no config.json).

## Fatias
- **S1 Painel do web no App.** `CyclePanel.cs` e `CycleDrawing.cs` entram no App por link (como o `ToolMarksStrip` faz no sentido contrário). O que é só do navegador (`NativeInput`, campo nativo do celular) vira uma classe vazia no App com a mesma assinatura. Cores pelos recursos do tema azul-escuro do App (classes "bar" e "primary").
- **S2 Gaveta e ligação ao editor.** Gaveta de 440 px à direita sobre a área do gráfico, título "Assistente de Ciclos · Fanuc". Botão "Ciclo" na barra do editor (entre Desfazer e Setup) e atalho F9. Ler o ciclo no cursor (`LatheCycleReader`), "Atualizar no programa" substitui as linhas lidas, "Inserir no programa" põe depois do cursor; status no rodapé como no web. Últimos valores por ciclo em `config.json` (`CycleValues`, ausente = nada guardado). Com Setup aberto, a gaveta não abre (um painel por vez).
- **S3 Outros controles e máquina de fresa.** Com MCS, Siemens ou máquina de fresa, a gaveta abre com uma frase: "A ajuda de ciclos existe por enquanto para torno Fanuc." Sem lista, sem gerar nada.
- **S4 Fotos e Volta.** Fotos 1280×720 do T1 (ficha de torno): catálogo, G71 lido das linhas 31-32, prévia "Atualizar", depois de atualizar. Uma do F1 com a frase do S3. Suíte do Core uma vez. Volta.

## Diferenças da imagem 04 (o que fica como no web)
- Os 3 passos são os do web (Cabeçalho, Aproximação, Ciclo), não "Catálogo / Parâmetros / Bloco e validação" da imagem; o catálogo é a lista com filtros.
- Os desenhos são os do web (`CycleDrawing`).

## Fora desta ficha (fichas próprias, se o Igor quiser)
- **Ciclos MCS 500** (`:CYC CALL 24 DLONG` com parâmetros nomeados e `LBS SET n` do perfil; só 22 reto, 23, 24, 33, que o `McsTranslator` entende). Gera G-code novo, então é G e vale para web e desktop juntos.
- Ciclos de fresa (G81/G83…) e Siemens (CYCLE95…).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Ritmo combinado em 20/12: suíte do Core uma vez no fim da ficha; fotos numa rodada só no fim.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste T1 no fim (ficha de torno).
- Volta em `docs/tarefas/DESK-CICLOS-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
