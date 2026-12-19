# Ficha DESK-TEMA-01: tema azul-escuro e moldura nova do Code desktop
Tamanho: M · Modelo: Sonnet com Plan Mode
Base: origin/dev em 203f208 · Ramo: ajuste-DESK-TEMA-01 · Pasta: C:\Projetos\_worktrees\DESK-TEMA-01
Objetivo: o Code desktop ganha as cores, o topo com abas grandes, a coluna de módulos e a barra do editor das telas aprovadas, sem perder nenhum comando que existe hoje.
Ler: @docs/tarefas/DESK-NOVO-01.md, @src/CncStudio.App/MainWindow.axaml, @src/CncStudio.App/App.axaml; imagens `desk-telas-02/01`, `03`, `07` (project files)
Pode mexer: `src/CncStudio.App/App.axaml`, `MainWindow.axaml`, `MainWindow.axaml.cs`, `MainWindow.Ribbon.cs`, `MainWindow.Modules.cs`, `Modules/ModuleRailStyle.cs`, `Modules/UiKit.cs`, `Graphics/GraphicsPanel.axaml` (só barra de cima e estilo), `Settings/AppSettings.cs` (só modo da tela), `tools/CncStudio.Screenshots/`
Não pode mexer: Core; `PlatformModules.cs` (protegido: se precisar, parar e pedir liberação); conta/licença (`Account/`) além de mudar o lugar do selo; CAM, Assist, Otimizador e Macro só herdam as cores, sem mudar layout
Testes autorizados a mudar: nenhum
Pronto quando (o Igor no .exe):
1. O Code abre azul-escuro, com o topo de 56 px: logo + "v1.3.0 · teste: N dias" à esquerda, abas Arquivo, Editar, Dividida, Simular, Config. (e Máquina só quando existir DNC) no meio, "Fresa (automático)" e o círculo da conta à direita, como na imagem 01.
2. Dividida mostra editor à esquerda e gráfico à direita; Editar alarga o editor; Simular alarga o gráfico com o editor ainda visível; a escolha fica salva.
3. Todo comando que existe hoje (lista abaixo) continua a um ou dois cliques; nada some.
4. Em 1280×720 nada corta nem sobrepõe; CAM, Otimizador, Macro e Assist abrem normais, só com as cores novas.
Decisões já tomadas: as de DESK-NOVO-01 (azul-escuro como o web; abas grandes; módulos à esquerda; editor sempre visível).

## Contexto (conferido no código)
- Hoje: coluna de módulos de 64 px (`ModuleRail`), faixa de 32 px com 4 abas pequenas (Arquivo, Editar, Simular, Saída) + combos Máquina e Controle + botão de tema, e uma faixa de comandos de 70 px. Gráfico e Estatísticas em `TabControl` (`ViewTabs`).
- Cores vêm de `App.axaml` (dicionário Dark/Light, grafite `#202329`/`#1B1D22`). Valem para todos os módulos.
- Inter já é registrada (`App.axaml.cs`); editor em Cascadia Mono/Consolas.

## Paleta (tirada das telas aprovadas e do web)
| Papel | Cor |
|---|---|
| Fundo da janela / editor | `#0D1117` |
| Painel / barra | `#161B22` |
| Cartão, campo | `#1C2330` / `#21262D` |
| Borda | `#30363D` |
| Texto / secundário / apagado | `#E6EDF3` / `#C9D1D9` / `#8B98A5` |
| Ação (laranja) e linha sob o topo | `#F08A24` (texto `#F5B26B`) |
| Aba ativa (seleção) | `#1F6FEB` |
| Pronto / OK | `#3DBE6A` |
| Pendência | `#E3B341` |
| Erro | `#FF7B72` |
Regra de cor já decidida: laranja = ação, azul = seleção, amarelo = pendência, verde = pronto.

## Onde vai cada comando de hoje
| Hoje | Depois |
|---|---|
| Novo, Abrir, Recentes, Salvar, Salvar como, Exemplos, Folha de setup, Comparar | Aba **Arquivo**: painel simples com esses botões (a tela 07 completa vem na DESK-INICIO-01). Ctrl+N/O/S continuam. |
| Desfazer, Procurar, ant./próx. T, Setup, Ciclo (Funções NC) | Barra do editor (imagem 01): nome do arquivo + chip do controle (Fanuc/Siemens/MCS) + esses botões. "Setup" abre o diálogo de hoje até a SETUP-DESK-01; "Ciclo" abre o Funções NC de hoje até a DESK-CICLOS-01. |
| Refazer, Substituir, Ir para linha, fonte A−/A+, Explicar, Fundo | Menu "⋯" no fim da barra do editor. Atalhos de teclado iguais. |
| Combo Máquina (Automático/Fresa/Torno) | Texto clicável "Fresa (automático)" no canto direito do topo, abre o mesmo menu. |
| Combo Controle | Chip do controle na barra do editor (mesmo menu). |
| Ferramentas, Bruto | Botão "Setup" (barra do editor e barra do gráfico). |
| Estatísticas, Só o gráfico | Estatísticas vira botão na barra do gráfico (painel de hoje até a DESK-ESTAT-01); "Só o gráfico" = aba Simular. F4 continua. |
| Tema claro/escuro, Sobre e licenças | Aba **Config.** abre um menu: Máquina (diálogo de hoje), Tema, Sobre e licenças. A tela 10 vem na DESK-CONFIG-01. |
| Selo da licença (rodapé) | Fica no rodapé (direita) e o texto "teste: N dias" também sob o logo. |

## Fatias
**S1 Paleta e estilos base.** Trocar o dicionário Dark de `App.axaml` pela paleta acima (mesmas chaves, para os outros módulos herdarem). Estilos comuns: botão de ação (laranja), botão normal, botão de aba grande, campo, combo, chip, cartão. Tema claro continua existindo com as cores de hoje (decisão pendente abaixo). Fotos de CAM, Otimizador, Macro e Assist antes/depois.
**S2 Topo e abas.** Faixa de 56 px no lugar das faixas de 32 + 70 px. Abas grandes com ícone e texto (ativa azul). Arquivo/Editar/Dividida/Simular mudam o modo da área do Code; Config. abre menu; Máquina fica escondida (nada de botão morto). Modo salvo em `AppSettings` (campo novo `CodeLayout`, ausente = Dividida).
**S3 Barra do editor e "⋯".** Barra da imagem 01 sobre o editor; menu "⋯" com o resto; abas de arquivos abertos continuam (acima da barra, como hoje).
**S4 Coluna de módulos e rodapé.** Coluna com ícone + nome embaixo e destaque laranja no ativo (imagem 01), só por estilo (`ModuleRailStyle.cs`). Rodapé: resumo da análise à esquerda, versão + licença à direita.
**S5 Conferência.** Fotos headless 1280×720 e 1920×1080 de: Code fresa F1, Code torno T1, Arquivo, Editar, Simular, CAM, Otimizador; comparar com 01/03/07. F1 e T1 abrem e simulam igual (mesmo número de avisos e tempo estimado).

## Testes
- Fatia só de tela: sem teste novo no Core (o App não tem projeto de teste). A conferência é pelas fotos headless e pela tabela de comandos na Volta.
- Portão de cada fatia: compilar App; na S5 a suíte do Core uma vez + `CamJobGoldenTests`.

## Riscos
- Trocar as chaves do Dark muda CAM e Assist também (desejado, mas pode deixar algum texto sem contraste): conferir nas fotos e ajustar só cor.
- Faixa de comandos sumindo: algum comando esquecido. A tabela acima é a lista de conferência na Volta, item por item.
- Em 1280×720 o topo tem logo + 6 abas + máquina + conta: abas com 110 px no máximo; se não couber, o texto da máquina encurta ("Fresa auto").
- Atalhos ligados a botões que mudaram de lugar.

## Decisões pendentes (perguntar antes da S1)
- Tema claro: manter com as cores de hoje (recomendado, nenhuma tela clara foi aprovada) ou tirar.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
