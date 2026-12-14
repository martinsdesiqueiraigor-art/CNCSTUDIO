<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoDNhspKrQZN9y67MWqwR42u)_

## WEB-GRAFICO-01: relatório
**Feito:** Code web no celular, em 5 fatias (um commit cada), conforme a ficha `docs/tarefas/WEB-GRAFICO-01.md` e a referência v2 aprovada pelo Igor em 11/12.
- S1 Cores fortes: opção no bloco 3D. O corte fica com a cor cheia da ferramenta, numa paleta saturada (`ScenePalette.TechnicalStrong`). Vale no torno, na fresa e nos voxels.
- S2 Definição alta: opção desligada por padrão. No celular a fresa usa 320 células (antes 200) e os voxels sobem para 240 por lado e 6 mi no total. No torno a volta da peça passa de 60 para 120 divisões. O PC não muda.
- S3 Abas: no celular, Código | Gráfico virou Arquivo | Editar | Simular | Configurações. Arquivo tem os itens do ☰, mais Abrir e Setup. Configurações tem todas as opções do Ver, cada uma na sua linha (inclusive "Fundo colorido nas linhas de movimento"). No celular, ☰, Abrir e Ver saem do cabeçalho.
- S4 Deitado (tela baixa e toque): uma aba por vez. As abas e o Início ficam numa coluna à esquerda e os botões do gráfico numa coluna à direita. Play e progresso ficam numa linha embaixo, fora do 3D. No Simular somem o cabeçalho, os textos de posição, o rodapé e a barra Início/Code da plataforma. O 3D foi de ~40% para ~80% da altura (915×412).
- S5 Atalhos: um alfinete em cada opção de Gráfico e 3D, nas Configurações. As opções marcadas viram botões no Simular: em pé numa linha abaixo da barra do gráfico, deitado na linha do play. De fábrica vêm Rápidos, Ferramenta e Painel, porque Cores por ferramenta já tem botão na barra do 3D. Ficam guardados em `cc.pins`.

**Arquivos:** `src/CncStudio.Core/Scene/ScenePalette.cs`, `src/CncStudio.Core/Scene/SceneMeshes.cs`, `src/CncStudio.Core/Scene/SimulationScene.cs`, `src/CncStudio.Core/Rendering/LatheSolidRenderer.cs`, `src/CncStudio.Core/Simulation/SimulationFactory.cs`, `src/CncStudio.Web/MainView.axaml`, `src/CncStudio.Web/MainView.axaml.cs`, `src/CncStudio.Web/MainView.Sim3D.cs`, `src/CncStudio.Web/WebInterop.cs`, `src/CncStudio.Web/wwwroot/web.js`, `src/CncStudio.Web/wwwroot/platform-ui.js`, `tests/CncStudio.Core.Tests/WebGrafico01Tests.cs` (novo), `docs/tarefas/WEB-GRAFICO-01.md`, este relatório.

**Testes:**
- Aprovados: `WebGrafico01Tests` (6 novos) e `SimulationFactoryTests`. A suíte do Core passou duas vezes, com 2.611 testes no portão da S1 e 2.614 no da S2. As fatias S3 a S5 não mexem no Core: só na web e em JS.
- Reprovados: nenhum.
- Não executados: suíte do Core depois da S3, porque o Core não mudou. A suíte completa fica com a Prévia.
- Teste mestre (8 G-codes): verde (dentro da suíte do Core no portão da S2). Nenhum G-code mudou.
- Testes alterados: nenhum.

**Conferido na nuvem (Chromium sem tela, build WASM de publicação, sem conta, exemplo REBAIXO_CANAL):**
- Em pé 412×860: abas, Arquivo, Configurações com alfinetes, Simular com atalhos, cores fortes no 3D do torno e o atalho Rápidos desligando os G00.
- Deitado 915×412 e 844×390: colunas, linha do play com atalhos, 3D grande e Editar com a coluna.
- PC 1280×720 sem toque: tudo igual a antes (☰, Abrir, Ver, código e gráfico lado a lado).
- Fotos na pasta do projeto `web-grafico-01/fotos/`.

**Não deu para conferir:** celular de verdade (toque, girar o aparelho, teclado), desempenho e memória da definição alta num celular fraco, 3D com conta (simulação passo a passo), fresa com voxels em HD e o MCS-REAL deitado. O desktop (.exe) não mudou.

**Limitações e pendências:**
- "Deitado" é tela com menos de 520 de altura e toque. Notebook com tela de toque e janela baixa também entra nesse modo.
- Na coluna da direita (deitado), os botões das vistas e o Setup podem ficar apertados num celular de menos de 360 de altura.
- A ficha falava em 144 divisões no torno; ficaram 120 (o dobro das 60 de hoje, e acerta o sextavado).

**Como validar (prévia do dev, celular):**
1. Abrir o Code, aba Simular, 3D, programa T1 ou MCS-REAL.
2. Configurações: ligar Cores por ferramenta e Cores fortes. Voltar ao Simular: o corte da T1 fica azul forte.
3. Configurações: marcar o alfinete de uma opção. Ela aparece como botão no Simular, e o botão liga e desliga junto com a caixa.
4. Deitar o celular: abas à esquerda, botões à direita, play embaixo e o 3D com quase toda a altura.
5. Ligar Definição alta: o 3D refaz, a peça do torno fica mais redonda e a fresa mais lisa. Conferir se o celular continua fluido.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxpkYpcQyYWDgvCnEd
