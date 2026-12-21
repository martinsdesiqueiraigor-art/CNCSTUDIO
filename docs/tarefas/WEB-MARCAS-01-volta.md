# WEB-MARCAS-01: Volta

**Pedido do Igor (20/12):** o que o PR 329 fez só no desktop também no Code web.

**Feito:** `ProblemMarks.cs` (do desktop) passa a ser compartilhado com o web (`Link` no csproj do Web, como o `LineMotionRenderer`). No web: ícone na margem (círculo = erro, triângulo = aviso, "i" = informação; coluna de 26 px para caber o dedo), número da linha colorido e em negrito, recuo de 12 px entre a margem e o texto, e o toque ou clique no ícone abre o cartão do problema (o mesmo cartão do botão "N avisos", com Anterior e Próximo). Duas opções novas em `ProblemMarks`: `DrawUnderline` (o web desliga: já tem o sublinhado ondulado e a faixa lateral próprios) e `IconWidth`. Tooltip fica só onde há mouse; no celular vale o toque.
**Decisão minha:** manter o sublinhado ondulado e a faixa de 4 px que o web já tinha, em vez de trocar por ponteado, para não mexer no que o Igor já aprovou no web. Se quiser ponteado igual ao desktop, é um ajuste pequeno.

**Conferido:** build do Web e do App sem erro. **Não conferido:** nada na tela. O web não carrega no Chromium headless da nuvem (fica em "Carregando…"), então não há foto; precisa ver na Prévia do dev (celular e PC), principalmente a largura da margem no celular e o toque no ícone.
**Testes:** nenhum alterado, nenhum novo (só tela).
