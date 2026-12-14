<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoDNhspKrQZN9y67MWqwR42u)_

## CODE-EDITAR-01: relatório
> Este ramo sai de cima do PR 280 (coluna do celular deitado e as fichas) e não depende do PR 281. Depois do merge do 280, aqui ficam só os commits desta ficha.

**Feito:**
- S1: barra no topo do Editar, rolando para o lado, com os grupos IR (Buscar, ◀T, T▶, Linha), EDITAR (Desfazer, Refazer, A−, A+) e NC (Renumerar, Formatar, que abrem os mesmos menus de hoje, agora para baixo). A fonte do código vai de 10 a 24 e fica guardada (`cc.fontsize`). No celular a barra de baixo sai; no PC ela continua.
- S2: Buscar abre uma linha com o campo, "3 de 12", ▲▼, Trocar (abre a linha da troca: Trocar e Todos) e fechar. Sem diferenciar maiúscula de minúscula. "Todos" troca tudo numa só ação: um Desfazer volta tudo. A busca e a troca ficam no Core (`EditorNavigation`), com teste.
- S3: ◀T e T▶ vão para a troca de ferramenta anterior e a próxima, parando na linha do próprio T (a troca vale no primeiro movimento, então a linha do T é procurada para cima, fora de comentário). Ao lado do nome do arquivo aparece "T2 de 4 · linha 24 de 44". Linha abre um campo com Ir, Início e Fim.
- S4: no celular, rolagem larga (30 px) à direita do código, com alça laranja arrastável e as marcas das trocas de ferramenta nas cores por ferramenta do 3D. A rolagem fina do editor some no celular.

**Arquivos:** `src/CncStudio.Core/Editing/EditorNavigation.cs` (novo), `tests/CncStudio.Core.Tests/CodeEditar01Tests.cs` (novo, 7 testes), `src/CncStudio.Web/MainView.EditorBar.cs` (novo), `src/CncStudio.Web/EditorScrollStrip.cs` (novo), `MainView.axaml`, `MainView.axaml.cs`, `MainView.Sim3D.cs`.

**Testes:**
- Aprovados: `CodeEditar01Tests` (7) e a suíte do Core inteira, 2621 (2 pulados).
- Reprovados: nenhum.
- Não executados: suíte completa do CI (fica com a Prévia).
- Teste mestre (8 G-codes): verde (dentro da suíte do Core).
- Testes alterados: nenhum.

**Conferido no navegador (build local, Chromium sem tela, 412×860 com toque, exemplo do torno):** a barra, a busca "g00 x" (2 de 9, linha marcada), T▶ parando no T0202, Linha → Fim, Trocar todos X100. → X120. (4 trocas) e um Desfazer voltando as 4, A− até 11, a rolagem com as marcas e o PC 1280×720 (barra em cima, barra de baixo mantida). Fotos em project files `code-editar-01/fotos/`.

**Achado e corrigido na conferência:** o app caía ao abrir (conversão do pincel laranja do rótulo do grupo) e o ✕ não aparecia na fonte do celular (virou um X desenhado).

**Limitações e pendências:**
- No celular real falta ver o teclado subindo com a busca aberta (a linha de busca fica em cima).
- As marcas da rolagem ficam pela linha do T; com quebra de linha ligada elas podem ficar um pouco fora do lugar exato.
- O Editar nativo (botão Editar) continua como hoje, sem a barra.
- Funções NC novas (tirar números, avanço %, rotação %) ficam para a CODE-NC-01, e o assistente de ciclos para a CODE-CICLOS-01.

**Como validar:**
1. Na prévia do dev, no celular, abra o Code na aba Editar.
2. Toque em Buscar, digite G00 e use ▲▼: a contagem acompanha e a linha fica marcada.
3. Abra Trocar, troque com Todos e depois toque em Desfazer uma vez: volta tudo.
4. Use ◀T e T▶: o editor para em cada T, e o texto ao lado do nome mostra "T2 de 4 · linha …".
5. Arraste a alça laranja da direita até o fim e volte; use A− e A+ e reabra o app: a fonte fica.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxpkYpcQyYWDgvCnEd
