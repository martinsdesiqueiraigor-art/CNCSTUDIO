# DESK-AVISOS-01: Volta

**Pedido do Igor (20/12, print do web):** no desktop, clicar em Avisos tem de abrir a janela com a informação e destacar a linha, como no web.

**Feito:** `MainWindow.Problems.cs`. O clique em "Erros" ou "Avisos" (rodapé do editor) abre o cartão: "Aviso 1 de 3 · linha 7", a mensagem, o texto da linha, "Como corrigir" (`DiagnosticAdvice`, o mesmo texto do web) e Anterior/Próximo (erros, depois avisos, depois informações). A linha do problema é selecionada inteira no editor e rolada para a vista. Clicar de novo no mesmo botão com o cartão aberto vai ao próximo.

**Mudança de comportamento:** os dois botões eram filtros da lista (liga/desliga). O clique agora abre o cartão e o filtro fica sempre ligado; a lista continua em "▸ abrir" e mostra tudo.
**Não feito:** o chip "N info" do print da maquete (informações entram no Anterior/Próximo, mas não há botão próprio).
**Conferido:** build do App sem erro. **Não conferido:** foto headless e .exe. Testes: nenhum alterado ou novo (só tela).
