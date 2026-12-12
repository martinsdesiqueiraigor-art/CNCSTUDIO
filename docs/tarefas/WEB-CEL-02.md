# Ficha WEB-CEL-02: Code web igual no celular e no PC (Módulos, aba Dividida, Visual)
Tamanho: M · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em ed0394e · Ramo: ajuste-WEB-CEL-02 · Pasta: C:\Projetos\_worktrees\WEB-CEL-02
Objetivo: reorganizar o Code web com a mesma aparência e as mesmas funções no celular (em pé e deitado) e no PC, conforme as imagens de referência de 12/12. Só muda a disposição pela largura da tela.
Ler: @src/CncStudio.Web/MainView.axaml · @src/CncStudio.Web/MainView.axaml.cs (opções com alfinete, ~linha 1250) · @src/CncStudio.Web/wwwroot/platform-ui.js
Pode mexer: @src/CncStudio.Web/ (exceto arquivos protegidos) · testes da web em tests/CncStudio.Core.Tests que cobrem o que mudou
Não pode mexer: versão desktop (src/CncStudio.App, .exe do Windows) fica como está; "PC" nesta ficha = web no navegador do computador. Também não: src/CncStudio.Core, account.js, manifest.webmanifest, service-worker.js, PlatformModules.cs
Testes autorizados a mudar: nenhum (perguntar se algum teste da web citar texto de botão que mudou)

Referência aprovada (project files `web-cel-02/`): `referencia-retrato.png`, `referencia-simular-em-pe.png`, `referencia-paisagem.png` (aprovadas 12/12) e `referencia-pc-1280x720.png` (PC web; abas no cabeçalho escolhidas pelo Igor 12/12). Protótipos do Igor ao lado (`prototipo-igor-*.jpg`).

## Fatias
**S1 · Cabeçalho e Módulos.** Botão "Módulos ▾" no lugar do seletor de comando no topo, no celular. Menu: Início da plataforma (separado por linha), Calculadoras, Macro, CAM e "Code (você está aqui)" apagado. O seletor de comando vira a pílula "MCS ▾" ao lado do nome do arquivo, e tocar nela abre a mesma lista. A barra de baixo Início | Code some no celular, porque o Início fica no Módulos. No PC vale o mesmo (Módulos no topo, pílula do comando, sem barra Início | Code, menu ☰ e Abrir do topo vão para Arquivo).

**S2 · Três telas em pé.** Abas Arquivo | Editar | Dividida | Simular | Config. Editar = só código, Dividida = código em cima e gráfico embaixo (como hoje), Simular = só gráfico. A última escolhida fica guardada (`localStorage cc.portraitview`) e volta na próxima abertura. Deitado continua com a barra da esquerda (Arquivo, Editar, Simular, Config., Início). No PC as mesmas 5 abas ficam no cabeçalho; Dividida no PC = lado a lado (substitui a seta de recolher o editor).

**S3 · Barra do Editar.** A barra que rola mantém Buscar, ◀T, T▶, Linha (mostra "30/69", linha atual/total), Desfazer, Refazer, A− nº A+ (tamanho da fonte; o rodapé "Fonte do código" sai), Renumerar e Formatar. Só Ciclo fica fixo à direita, fora da rolagem. A linha do arquivo fica: nome · pílula do comando · ⚠ avisos · "✎ Editar texto" (o antigo "Editar", que abre o editor nativo). O rodapé "Ln, Col" e a faixa Renumerar/Formatar/Desfazer saem no celular e no PC. No PC a barra cabe sem rolar e "Editar texto" não aparece (o teclado do PC já escreve no código).

**S4 · Simulador (celular e PC).** A linha do tempo ganha faixa própria, acima dos controles, com as marcas ▼ das trocas de ferramenta. Embaixo ficam só: ⚠ N G00, |◀ ◀ ▶ ▶ ▶|, Visual e velocidade. As pílulas soltas entram no balão "Visual", que mostra as opções com alfinete 📌 de Config. (como hoje), e "Fortes" passa a se chamar "Cores fortes". No fim do Visual vai a legenda com nome (T1 desbaste, T5 broca). A legenda curta T1/T5 também aparece embaixo do painel no gráfico quando há mais de 1 ferramenta. O ▸ do painel vira ⌄ (abre os detalhes). Os botões do gráfico ficam numa coluna à direita: 2D/3D, Ajustar, Cotas, Setup, Vista.

Pronto quando (o Igor no celular, prévia dev):
1. Em pé: as abas Editar, Dividida e Simular trocam a tela, e a escolha volta depois de fechar e abrir.
2. Módulos abre Início, Calculadoras, Macro e CAM; a pílula MCS troca o comando; não há barra Início | Code embaixo.
3. Barra do Editar com ◀T/T▶, Linha, A−/A+ rolando e Ciclo fixo; "Editar texto" abre o teclado.
4. Simular (em pé e deitado) com linha do tempo própria, Visual com Cores fortes e legenda T1/T5.
5. PC 1280×720 igual à `referencia-pc-1280x720.png`: mesmas abas, botões e simulador do celular, Dividida lado a lado.

Decisões já tomadas (Igor, 12/12): 3 telas como abas (Dividida); nome "Editar texto"; "Cores fortes" (não existe "Cortes"); Visual = opções com alfinete; Config. continua aba. Celular e PC com a mesma aparência e funções (pedido do Igor, 12/12).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Fotos do celular em 412×915 (em pé) e 915×412 (deitado), comparadas com as referências.
- Volta em `docs/tarefas/WEB-CEL-02-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
