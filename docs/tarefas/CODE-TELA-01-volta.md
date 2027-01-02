## CODE-TELA-01: relatório
Painel Posição ao vivo e móvel, e botões da vista dentro do gráfico, em 31/12/2026. Ficha: `docs/tarefas/CODE-TELA-01.md`. Aprovada pelo Igor na conversa ("Sim, tudo").

**Base:** `dev` em 2033174.

**Feito:**
1. **Ao vivo (N25).** O painel recebia só o número do movimento e ficava parado no começo dele durante o play e na pausa. Agora recebe a posição da ferramenta: X, Y, Z, A, B e FALTA correm juntos, e linha, G, avanço e ferramenta são os do movimento em andamento. Parado na ponta de um movimento, mostra o mesmo de antes.
2. **Móvel.** Arrasta pelo título e aumenta pelo canto de baixo, de 0,8 a 2,5 vezes, com os números juntos. Não sai do gráfico. Perto da borda, recua para continuar crescendo. Dois cliques no título voltam ao padrão. Lugar e tamanho ficam no `config.json`, em três campos opcionais.
3. **Barra no gráfico.** Modo, vistas, Ajustar, medir, Cotas, Trajetória, Rápidos, Ferramenta e Mostrar flutuam no gráfico. Encolhe em duas etapas quando falta espaço: primeiro os três atalhos ficam só no Mostrar, depois as vistas ficam só com o ícone. Se ainda assim não couber ao lado do painel, o painel no lugar de fábrica desce. Setup e Estatísticas foram para o cabeçalho. No Simular a faixa some; na Dividida fica só sobre o editor. O cubo de vistas do CAM aparece no 3D.

**Testes:**
- Novos: `CodeTela01Tests` (5), do Core: meio do movimento, primeiro movimento, igual a antes nas pontas, torno em diâmetro e ângulo do 4º eixo.
- Suíte do Core: 4.040 aprovados, 2 ignorados (já eram), com o teste mestre dos 8 G-codes. Depois dela só mudou a tela.
- Janela real sem tela, no Linux, em 1280×720 e 1600×900, com mouse simulado: arrastar, passar da borda, aumentar, reabrir e dois cliques.
- Painel igual à ferramenta no play e na pausa em G54, G55, G57 e G505, com a peça girada.
- Testes antigos alterados: nenhum. G-codes de referência: nenhum mudou.

**Não conferido:**
- O `.exe` do Windows e o 3D pela placa de vídeo com a barra, o cubo e o painel por cima.
- F1. A T1 só foi aberta, sem o roteiro completo.
- `CncStudio.App.Tests`, que só roda no Windows.
- Giro puro da mesa, sem X, Y ou Z: a posição da ferramenta não muda nele, então o ângulo do painel pula do começo para o fim.

**Diferença da ficha:** as fatias 2 e 3 saíram num commit só, porque a barra e o painel dividem o mesmo espaço e os mesmos arquivos.

**Como validar no `.exe`:** abrir um programa, tocar o play a 1× e comparar o painel com a ferramenta. Arrastar e aumentar o painel, fechar e abrir o programa. Passar por Editar, Dividida e Simular, no 2D, 2D + 3D e 3D.
