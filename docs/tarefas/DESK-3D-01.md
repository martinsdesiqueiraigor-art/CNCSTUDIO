# Ficha DESK-3D-01: gráfico 3D do .exe no nível do web
Tamanho: G (OpenGL do desktop; câmera e luz mexem no que o Igor vê o tempo todo) · Modelo: Opus
Base: origin/dev em 0fef462 · Ramo: claude/desk-3d-01
Objetivo: o desenho da simulação no .exe fica tão bom quanto o do Code web com o mesmo programa. Origem: Igor 20/12, que testou o .exe do dev (build 603) com o PROGRAMAT1.nc e achou o web melhor na rosca, nas bordas serrilhadas, no enquadramento, na perspectiva da vista Frente, nas cores e nas cotas.
Ler: @src/CncStudio.App/Graphics/GlSceneView.cs, @src/CncStudio.Web/wwwroot/scene3d.js, @src/CncStudio.Core/Scene/SceneCamera.cs, @src/CncStudio.Web/MainView.Sim3D.cs (cores fortes e HD)
Pode mexer: src/CncStudio.App/Graphics/, App/Settings/AppSettings.cs, App/MainWindow.axaml (só os menus Setup e Mais), Core `Scene/` só para uma projeção ortográfica nova e opção de paleta (sem mudar o que o web usa), testes novos `Desk3d01Tests`
Não pode mexer: o web (scene3d.js, Scene3DView.cs), as simulações, os 8 G-codes, arquivos protegidos
Testes autorizados a mudar: nenhum (só testes novos)

## O que o web tem e o .exe não (lido do código, a confirmar no .exe)
| Item | Web | .exe hoje |
|---|---|---|
| Vistas Frente, Topo e Lado | ortográficas (só a Iso em perspectiva) | sempre em perspectiva |
| Bordas | antialias ligado, resolução até 2× | sem suavização |
| Luz | céu e sol, material fosco, arestas finas e translúcidas | sombreado simples (difusa + brilho fraco) |
| Cores fortes (corte bem visível no bruto) | opção | não existe |
| HD | opção: torno com mais segmentos e tolerância 0,005 | torno sempre normal (0,01) |
| Cotas (Ø e comprimento) | botão Cotas | não existe |
| Enquadramento | o Ajustar pega a peça | placa e suporte entram no quadro e a peça fica pequena |

## Fatias
- **S0 Menus que ficam abertos** (pequena, App): "Setup ▾" e "⋯ Mais" são Flyouts com botões simples e nada os fecha depois da escolha. Fechar o Flyout ao clicar em qualquer item (achado do Igor, build 603).
- **S1 Câmera**: projeção ortográfica nas vistas Frente, Topo e Lado (Iso fica em perspectiva); Ajustar enquadra a peça (e o corte), não a placa nem o suporte. Core: uma projeção ortográfica nova em `SceneCamera`, sem mudar a atual. Testes novos da matriz.
- **S2 Antialias**: desenhar num buffer multiamostrado e copiar para o quadro do Avalonia; se o driver não aceitar, volta ao desenho de hoje sem erro.
- **S3 Luz e arestas**: sombreado com luz de céu e sol e material fosco, e arestas finas translúcidas, na mesma receita do web (`MeshStandardMaterial`, arestas com opacidade 0,55).
- **S4 Cores fortes e HD**: duas caixas no painel do gráfico ("Cores fortes" e "HD"), guardadas no config.json, como no web. Cores fortes usa a paleta `TechnicalStrong` do Core; HD liga `SimulationScene.HighDetail` e a tolerância 0,005 do torno. A rosca é conferida aqui (comparar com o web no mesmo T1); se não melhorar só com HD e antialias, vira achado com ficha própria.
- **S5 Cotas**: botão Cotas com Ø e comprimento do bruto, a partir de `StockDimensions` do Core (o web já usa), desenhados por cima do 3D. Se pesar demais, vira PR próprio (DESK-3D-COTAS-01).
- **S6 Volta**: suíte do Core uma vez (mexe no Core) e Volta.

## Riscos e o que não dá para testar aqui
- O OpenGL do .exe não aparece na nuvem (sem GPU): S2 e S3 só o Igor vê, no .exe do dev, com o mesmo PROGRAMAT1.nc dos dois lados. S1 (matriz), S4 (opções, paletas) e S0 (menus) têm teste ou foto aqui.
- Antialias em driver antigo pode falhar: por isso o desenho de hoje fica como saída.
- Cores e luz são gosto: o Igor compara com o web e ajustamos numa segunda rodada.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). Como mexe no Core, a suíte do Core uma vez antes do PR.
- Fotos só do F1 e do T1 (3D só se der na tela da nuvem), numa rodada no fim, 1280×720.
- Teste existente só muda se a ficha listar qual e por quê. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Volta em `docs/tarefas/DESK-3D-01-volta.md`.
