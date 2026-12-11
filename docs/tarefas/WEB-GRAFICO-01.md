# Ficha WEB-GRAFICO-01: Code web no celular (abas, cores, definição, atalhos, deitado)
Tamanho: M · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em ece24a9 · Ramo: ajuste-WEB-GRAFICO-01 · Pasta: C:\Projetos\_worktrees\WEB-GRAFICO-01
Objetivo: o Code web ficar melhor de usar no celular: 4 abas (Arquivo, Editar, Simular, Configurações) no lugar de Código | Gráfico, cores de corte fortes, definição maior opcional, atalhos fixos e o 3D grande com o celular deitado.
Ler: @src/CncStudio.Web/MainView.axaml · @src/CncStudio.Web/MainView.axaml.cs (BuildDisplayMenu, OnSizeChanged, ApplyCompact) · @src/CncStudio.Core/Scene/ScenePalette.cs
Pode mexer: `src/CncStudio.Web/` (menos os arquivos protegidos), `src/CncStudio.Web/wwwroot/platform-ui.js` (só esconder a barra Início/Code deitado), `src/CncStudio.Core/Scene/ScenePalette.cs`, `src/CncStudio.Core/Scene/SceneMeshes.cs` (só divisões da revolução por parâmetro), `src/CncStudio.Core/Simulation/SimulationFactory.cs`, testes novos em `tests/CncStudio.Core.Tests/`.
Não pode mexer: desktop (`src/CncStudio.App`), G-code, formato de arquivo, `account.js`, `service-worker.js`, `manifest.webmanifest`.
Testes autorizados a mudar: nenhum (só testes novos).
Referência de tela: project files `web-grafico-01/referencia-grafico-celular-v2.png` (aprovar antes; a v1 ficou superada pela ideia das abas). Fotos de hoje em `web-grafico-01/hoje/`.

Pronto quando (o Igor no celular, prévia do dev):
1. Ver > 3D > "Cores fortes" ligado: o corte da T1 aparece azul forte sobre o bege, no torno e na fresa; desligado fica como hoje; a escolha fica guardada.
2. Ver > 3D > "Definição alta (mais pesada)" vem desligado; ligado, a fresa usa a grade do PC e o torno fica mais redondo; o 3D refaz na hora.
3. No celular as abas Arquivo, Editar, Simular e Configurações substituem Código | Gráfico: Arquivo tem tudo do ☰ (e o Abrir), Editar é o código, Simular é o gráfico, Configurações tem tudo do Ver numa página.
4. As opções marcadas com 📌 nas Configurações aparecem como botões fixos (em pé numa linha abaixo da barra do gráfico; deitado na coluna da direita) e ficam iguais à caixa do Ver.
5. Celular deitado (MCS-REAL e T1): o 3D usa ~85% da altura, nada do app fica por cima dele, play e progresso numa linha só embaixo.
6. No PC (1280×720) tudo igual a hoje (código e gráfico lado a lado, ☰ e Ver no lugar).

Decisões já tomadas: ficha e imagem v2 aprovadas pelo Igor (11/12), com a observação de que "Fundo colorido nas linhas de movimento" tem de estar nas Configurações; as 4 coisas numa ficha só (Igor, 11/12); abas Arquivo, Editar, Simular, Configurações no lugar de Código | Gráfico (ideia do Igor, 11/12); cores fortes e definição alta são opções, a definição desligada por padrão. Atalhos: o próprio Igor escolhe com 📌 nas Configurações; de fábrica vêm Cores por ferramenta, Rápidos, Ferramenta e Painel.

## O que vi hoje (dev ece24a9, build na nuvem)
- Cores: no modo técnico o corte é a cor da T clareada (`ScenePalette.Machined`: até 35% de branco; no torno e voxels sempre com profundidade 0,35) e a luz clareia mais. O azul da T1 (0x3F7CC0) vira azul claro sobre o bege 0xD9BC8C.
- Definição: `SimulationFactory.CellsFor` usa 200 células no celular e 400 no PC (voxels 160 × 2,5 mi contra 320 × 16 mi). O torno já corta em fatias de 0,05 mm; o que parece "baixo" nele são as 72 divisões da revolução.
- Deitado: com 915 de largura (mais que 760) a tela não entra no modo celular: código e gráfico lado a lado. O 3D fica com ~150 px de 412 e a barra de play flutua por cima dele. Mesmo recolhendo o código, cabeçalho (62), barra do gráfico (52), legenda e textos (80) e a barra Início/Code (55) comem ~60% da altura.
- Menu Ver: 14 opções em 4 blocos; só Cores por ferramenta tem botão fixo. O ☰ tem 11 itens (Programa, Ferramentas do programa, Conta).

## Fatias (ordem)
**S1 Cores fortes (P).** `ScenePalette.TechnicalStrong`: paleta saturada (T1 0x0047E0, T2 0xE85D00, T3 0x00963A, T4 0x9B00D9, T5 0xD6B000, T6 0x00A3B0, T7 0xD6004F, T8 0x5C6B00) e `Machined` com a cor cheia, sem clarear. Opção "Cores fortes" no bloco 3D do Ver (`cc.strongcolors`); legenda e botão usam a mesma paleta. Só vale com Cores por ferramenta ligado. Testes novos: cor cheia por T e contraste mínimo de cada cor com o bruto.

**S2 Definição alta (P).** `SimulationFactory.CellsFor(width, height, high)`: com `high` o celular usa a regra do PC na fresa; voxels com teto intermediário (240 × 6 mi) para não estourar a memória do navegador. Torno: 144 divisões na revolução só com `high`. Opção "Definição alta (mais pesada)" no Ver, desligada (`cc.hd`); trocar refaz o 3D. Testes novos em `SimulationFactoryTests` (sem mudar os existentes).

**S3 Abas no celular (M).** No modo celular, Código | Gráfico vira Arquivo | Editar | Simular | Configurações. Arquivo = página com os itens do ☰ de hoje, mais Abrir e Setup (o botão Abrir e o ☰ saem do cabeçalho no celular). Configurações = página com todas as opções do Ver, cada uma na sua linha e com o nome inteiro: Gráfico (Trajetória, Rápidos (G00), Ferramenta, Painel de controle, Meia seção (torno), Percurso à frente), 3D (Cores por ferramenta, Cores fortes, Definição alta, Material transparente, Fundo claro), Código (Quebrar linhas longas, Fundo colorido nas linhas de movimento), Aparência (Modo claro do app, Tema CMYK, Vibrar ao tocar nos botões) e a Legenda. Nenhuma opção do Ver de hoje pode faltar (o botão Ver sai da barra do gráfico no celular). Sendo página, não precisa esconder o 3D como o menu Ver faz hoje. PC sem mudança.

**S4 Celular deitado (M).** Novo modo "deitado" = altura < 520 e toque (não depende da largura). Nele: uma aba por vez, as 4 abas e o Início da plataforma viram coluna à esquerda, o cabeçalho some, barra do gráfico vira coluna à direita, play + progresso + velocidade + legenda numa linha, rodapé de texto some (mensagem vai para Configurações), painel de posição começa recolhido. Em pé e PC sem mudança. Fotos 915×412 e 844×390 antes/depois.

**S5 Atalhos (P).** 📌 em cada opção das Configurações (`cc.pins`); as marcadas viram botões fixos no Simular, ligados à mesma caixa (sempre iguais, mesmo `cc.*`). Em pé: linha abaixo da barra do gráfico; deitado: coluna da direita (S4).

## Riscos
- O 3D é um elemento do navegador por cima do Avalonia: nada pode flutuar sobre ele. Por isso deitado tudo vai para colunas e uma linha, não por cima.
- Definição alta pode travar celular fraco (memória do WASM, tempo para refazer o 3D). Teto dos voxels menor que o do PC e aviso "mais pesada" no nome.
- Detectar "deitado" por altura + toque: notebook com tela de toque e janela baixa também entra. Aceitável; conferir em 1280×720 sem toque.
- Abas: quem já usa Código | Gráfico muda o costume; os itens só mudam de lugar, nenhum some. Teclado e Balão do Editar seguem como hoje.
- A barra Início/Code é da plataforma (`platform-ui.js`), usada pelos outros módulos: esconder só quando o Code está deitado.
- Não dá para conferir na nuvem: celular real, desempenho da definição alta, 3D depois de entrar com conta.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
