<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoDNhspKrQZN9y67MWqwR42u)_

## WEB-GRAFICO-02: relatório
**Feito:**
- S1: o Setup é um botão escrito "Setup", em laranja, em todas as telas. O `IconSetup` saiu (era o mesmo cubo da vista isométrica).
- S2: no celular, Setup, Ajustar e as vistas ficam soltos no canto direito do 3D, abaixo do Cotas (HTML no `scene3d.js`, `setGraphTools`). O toque volta ao C# pelo mesmo callback da barra flutuante (`tool:<id>`). A vista escolhida fica marcada. Deitado (gráfico baixo), as vistas ficam numa linha.
- S3: no 2D, os mesmos botões num painel do Avalonia (`FloatTools`) por cima do backplot, no mesmo canto. O `FitPadding` reserva 76 px à direita, e no 3D o Ajustar enquadra com 56 px livres de cada lado (`FitReserve`).
- S4: no celular a barra de cima do gráfico fica só com 2D/3D. Em pé, os atalhos 📌 vão para a mesma linha. Cores por ferramenta entrou nos atalhos de fábrica (`colors,rapids,tool,panel`), só para quem nunca mexeu nos alfinetes. Deitado, a coluna da direita tem só 2D/3D.
- S2 a S4 foram num commit só: as três mexem nas mesmas funções (`UpdateGraphTools`) e não fazem sentido separadas.

**Arquivos:** `src/CncStudio.Web/MainView.axaml`, `MainView.axaml.cs`, `MainView.Sim3D.cs`, `MainView.GraphTools.cs` (novo), `Scene3DView.cs`, `wwwroot/scene3d.js`.

**Testes:**
- Aprovados: suíte do Core, 2614 (2 pulados). O Core não mudou.
- Reprovados: nenhum.
- Não executados: suíte completa do CI (fica com a Prévia).
- Teste mestre (8 G-codes): verde (dentro da suíte do Core).
- Testes alterados: nenhum.

**Conferido no navegador (build local, Chromium sem tela, exemplo T1 do torno):** em pé 412×860 no 2D e no 3D, a vista de cima pelo botão solto, deitado 915×412 e PC 1280×720 (só o Setup mudou, agora escrito). Fotos em project files `web-grafico-02/fotos/`.

**Limitações e pendências:**
- Não conferi um programa de fresa no 2D em pé (as 3 vistas soltas no 2D). O código é o mesmo do 3D.
- No celular real falta ver se o toque nos botões soltos não gira o 3D (o evento é parado como no Cotas).

**Como validar:**
1. Na prévia do dev, no celular em pé, abra o Code e vá em Simular.
2. A barra de cima tem só 2D/3D e os atalhos (Cores, Rápidos, Ferramenta, Painel).
3. No canto direito: Setup (laranja), Ajustar e, no 3D, as 3 vistas abaixo do Cotas. Toque numa vista: ela fica marcada.
4. Deite o celular: a coluna da direita tem só 2D/3D, e os botões continuam soltos sobre o gráfico.
5. No PC nada muda, só o Setup agora é escrito.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxpkYpcQyYWDgvCnEd
