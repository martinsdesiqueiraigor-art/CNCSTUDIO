# Volta DESK-3D-01: gráfico 3D do .exe no nível do web

Base: `origin/claude/desk-3d-01` em 47c0f45 (ficha sobre o `dev` 0fef462) · Ramo: `ajuste-DESK-3D-01`. Ficha aprovada pelo Igor em 20/12; plano aprovado com S5 ligando o `StockDimensions` do web e com uma rodada única de teste visual no fim.

## O que mudou, por fatia
- **S0 Menus** (`MainWindow.axaml.cs`): "Setup ▾" e "⋯ Mais" fecham ao clicar num item. Ficam abertos só "Funções NC ▸" (abre o submenu) e A−/A+ (para ajustar a fonte várias vezes). Os itens do submenu Funções NC também fecham o "Mais".
- **S1 Câmera**:
  - Core (`SceneCamera`): `OrthographicViewProjection`, `OrthographicHalfHeight` e `OrthographicEye`, com o mesmo enquadramento do web (VISTA-ORTO-01): meia altura = distância × tan(abertura/2) e olho recuado. `PartBounds` dá a caixa só da peça (material e corte). `ViewProjection` (perspectiva) não mudou; o web não usa nada novo.
  - App (`GlSceneView`): Frente, Topo e Lado sem perspectiva, Iso em perspectiva. Ajustar enquadra a peça, não a placa, a morsa nem o suporte (sem material, a cena toda). Sem perspectiva, arrastar com o botão esquerdo desloca, como no web. O clique (seleção) usa raios paralelos.
  - Só no gráfico do Code (`CodeViews="True"`). O CAM, que usa a mesma vista 3D, não mudou.
- **S2 Antialias** (`GlSceneView`): desenha num quadro com 4 amostras por pixel e copia para o quadro do Avalonia. As funções vêm da placa (`glRenderbufferStorageMultisample`, `glBlitFramebuffer`), como o `glBlendFunc` que já era usado. Se faltar função, o quadro não fechar ou a cópia der erro, volta sozinho ao desenho direto, sem erro na tela.
- **S3 Luz e arestas** (`GlSceneView`, shader): a receita do web (three.js r169, `MeshStandardMaterial`):
  - Céu branco e chão 0x6a7482 (força 1,05, vindo de +Y, como o padrão do three) e sol 0,95 por trás do ombro de quem olha, na mesma fórmula do web.
  - Peça e corte foscos (rugosidade 0,88); ferramenta com brilho metálico (0,45 / 0,38); o resto 0,1 / 0,7.
  - Cor do vértice tratada como linear e saída em sRGB, como o web.
  - Ajuste fino de ×1,6 na luz, medido no PC do Igor: sem ele o .exe saía ~20% mais escuro que o web na mesma vista.
  - Arestas com opacidade 0,55; trajetória e eixos seguem opacos.
- **S4 Cores fortes e HD** (`GraphicsPanel`, `AppSettings`, `MainWindow.axaml.cs`): duas caixas no menu do gráfico.
  - "Cores fortes" (ativa com o Modo técnico) usa `ScenePalette.TechnicalStrong`.
  - "HD" liga `SimulationScene.HighDetail` e a tolerância 0,005 mm do torno (sem HD, a tolerância 0 de sempre do desktop).
  - As duas ficam guardadas no config.json (`StrongColors3D`, `HighDetail3D`).
  - Na fresa, o HD do web também aumenta a grade; aqui a grade do desktop (400) não mudou.
- **S5 Cotas** (`DimensionOverlay.cs` novo, `GraphicsPanel`, `CncStudio.App.csproj`):
  - `StockDimensions.cs` e `BrazilianCulture.cs` do web ligados no App por link de arquivo, como o `CycleDrawing.cs`. Nenhum arquivo do web mudou.
  - Botão "Cotas" ao lado do Ajustar, ligado por padrão (não é guardado). Aparece só com bruto conhecido (setup ou comentário BRUTO), pela mesma regra do web.
  - Ø e comprimento no torno; X, Y e Z na fresa. Linhas e balão desenhados por cima do 3D, seguindo a câmera.

Fora do escopo escrito da ficha, mas necessário: `MainWindow.axaml.cs` (S0: fechar os menus; S4: guardar as opções; S5: passar o texto do programa ao gráfico). Mudanças pequenas, só de ligação.

## Conferido
- Compilação do App sem erro em cada fatia.
- `Desk3d01Tests` (5 testes novos):
  - a vista sem perspectiva não muda com a profundidade;
  - tem o mesmo enquadramento da perspectiva no alvo;
  - não recorta a peça com muito zoom;
  - a perspectiva continua igual;
  - a caixa da peça ignora a placa e a ferramenta.
- Suíte do Core uma vez, no Windows: 2865 ok, 2 pulados, 1 falha. A falha é `Mcs01Tests.AfterACycleTheMoveModeAndFeedComeBack` e **não é desta missão**:
  - o teste troca `":F0.2\n"` no texto do programa, e a cópia do Windows tem os fontes em CRLF (`core.autocrlf=true`);
  - falha igual rodando só a classe, 3 vezes;
  - no CI (Linux, LF) deve passar. Vale o resultado do CI do PR.
- **No .exe desta pasta (PC do Igor, PROGRAMAT1.nc, vista Frente, fim do programa, Modo técnico, Cores fortes e HD), ao lado do print do web:**
  - Frente sem perspectiva. A peça ocupa o gráfico (o Ajustar não pega mais a placa nem o suporte).
  - Cotas Ø50 e Comprimento 80 no lugar certo. O botão Cotas aparece.
  - A rosca mostra os filetes separados (antes era uma malha cinza).
  - Bordas lisas.
  - Cores iguais às do web, medidas pixel a pixel:

    | Cor | .exe | web |
    |---|---|---|
    | azul | 3,70,125 | 11,71,125 |
    | laranja | 98,68,0 | 106,71,5 |
    | roxo | 107,3,128 | 104,28,119 |

  - "Cores fortes" e "HD" voltam ligadas depois de fechar e abrir o .exe (config.json).
  - Fotos em `docs/tarefas/DESK-3D-01-fotos/`: `exe-antes-frente-T1.jpg`, `web-frente-T1.jpg` e `exe-depois-frente-T1.jpg` (tela do PC, 1456×819).

## Não deu para conferir
- O antialias numa placa que recuse o quadro multiamostrado (a volta ao desenho direto não foi forçada).
- O F1 (fresa) no .exe e as fotos a 1280×720: a rodada foi só com o PROGRAMAT1 (torno), como o Igor pediu, para economizar.
- O menu Setup fechando (S0) não foi clicado no .exe; foi conferido só pela compilação.
- Meia seção: no web, a peça aparece inteira na vista Frente; no .exe, com "Meia seção" ligada (padrão), a metade de cima mostra o corte bege. A diferença vem da opção, não do desenho.

## Testes alterados
Nenhum. Só testes novos (`Desk3d01Tests`). Os 8 G-codes não mudaram.

## Decisões pendentes
- Cores e luz são questão de gosto: o Igor compara com o web e, se for preciso, ajustamos numa segunda rodada.
- Rosca: conferir se o HD e o antialias bastam. Se não bastarem, vira ficha própria.
- HD na fresa (grade maior, como no web): fica para outra ficha, se o Igor quiser.
