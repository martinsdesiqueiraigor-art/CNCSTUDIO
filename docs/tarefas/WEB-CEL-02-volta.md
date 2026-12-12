<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoMkXb8rqFTMTedKrAnXp3Vc)_

## WEB-CEL-02: relatório
**Feito:** Code web igual no celular e no PC (só a web; o desktop .exe não mudou), pelas referências aprovadas em 12/12 (project files `web-cel-02/`).
- S1: botão **Módulos** no cabeçalho (Início da plataforma, Calculadoras, Macro, CAM); comando Fanuc/Siemens/MCS virou pílula ao lado do nome do arquivo; a barra de baixo Início | Code saiu do Code.
- S2: abas **Arquivo | Editar | Dividida | Simular | Config.** no celular em pé (linha própria) e no PC (no cabeçalho). Dividida: em pé um em cima do outro, no PC lado a lado. A última tela escolhida volta (`cc.view`). No PC, Abrir, ☰ e Ver saíram do topo (estão em Arquivo e Config.); a seta de recolher o editor saiu (aba Simular).
- S3: barra do Editar com **Ciclo fixo** à direita, **Linha** mostrando "linha/total", **A− tamanho A+**, rodapé Ln/Col e faixa Renumerar/Formatar/Desfazer fora; "Editar" virou **Editar texto** (só no toque).
- S4: simulação com a **linha do tempo numa faixa própria**; embaixo ⚠ G00, play no meio, **Visual** e velocidade. Visual mostra as opções com alfinete de Config. e a legenda; "Fortes" virou **Cores fortes**; botões do gráfico em coluna à direita também no PC.

**Arquivos:** `src/CncStudio.Web/MainView.axaml`, `MainView.axaml.cs`, `MainView.EditorBar.cs`, `MainView.GraphTools.cs`, `MainView.Sim3D.cs`, `WebInterop.cs`, `wwwroot/web.js`, `wwwroot/platform-ui.js`; ficha e este relatório em `docs/tarefas/`.

**Testes:**
- Aprovados: `CncStudio.Core.Tests` inteiro uma vez no fim, 2637 aprovados, 2 pulados (o Core não mudou).
- Reprovados: nenhum.
- Não executados: testes de tela da web não existem; conferido por fotos no Chromium da nuvem (412×860 em pé, 915×412 deitado, 1280×720 PC), em `web-cel-02/fotos/`.
- Teste mestre (8 G-codes): verde (dentro da suíte do Core).
- Testes alterados: nenhum.

**Limitações e pendências:**
- Legenda T1/T5 fica no rodapé da simulação e no fim do Visual, não embaixo do painel: o 3D é uma camada do navegador e nada do app fica por cima dele.
- Enquanto o Visual ou o Módulos estão abertos, o 3D some (igual aos outros menus de hoje).
- A barra de play que flutuava dentro do 3D saiu: a barra fica sempre no rodapé.
- No PC continua o modo 2D + 3D lado a lado (o celular não tem largura para ele).
- O Visual mostra os alfinetes de fábrica (Rápidos, Ferramenta, Painel, Cores) para quem nunca mexeu; para ter Meia seção, Cores fortes, HD e Transp. como no protótipo, marcar o alfinete em Config.
- Não deu para conferir: toque real no celular (teclado, Editar texto) e Calculadoras/Macro/CAM abrindo de verdade (precisa de conta).

**Como validar (prévia do dev, celular e PC):**
1. Abrir o Code: não há barra Início | Code embaixo; tocar **Módulos** e ver Início, Calculadoras, Macro e CAM.
2. Em pé, tocar **Dividida**, depois **Simular**; fechar e abrir o app: volta na última aba.
3. Na barra do Editar, rolar para o lado: Ciclo fica parado à direita; A−/A+ mudam o número; Linha mostra a posição.
4. Em Simular, tocar **Visual**: ligar e desligar Painel; ver a legenda T1/T2 embaixo.
5. No PC (1280×720): mesmas abas no cabeçalho, Dividida lado a lado, o mesmo rodapé da simulação.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DwAyv7MfLmGeJvbYbB
