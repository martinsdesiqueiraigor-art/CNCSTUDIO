# DESK-MARCAS-01: Volta

**Feito (S0 a S3, um commit só por ser uma peça pequena e ligada):** `Highlighting/ProblemMarks.cs`. Recuo de 12 px entre a margem e o texto (S0); ícone na margem (círculo = erro, triângulo = aviso, "i" = informação), número da linha colorido e em negrito, sublinhado ponteado no trecho (coluna e tamanho do diagnóstico; sem coluna, a linha sem os espaços das pontas) (S1, S2); tooltip com a mensagem e clique no ícone que abre o cartão do PR 328 naquele problema (S3). Numa linha com vários, vale o mais grave. Os números de linha do AvaloniaEdit foram trocados por uma margem própria (mesma fonte e cor padrão, em negrito só na linha com problema).

**Conferido:** build do App sem erro; foto headless 1280×720 com erro, aviso e informação (`desk-marcas-01/fotos/1-marcas.png`): ícones, números, sublinhado e recuo aparecem.
**Não conferido:** tooltip e clique no ícone com o mouse (headless não passou o ponteiro), cartão aberto pelo ícone, programa de 6 mil linhas ao rolar, tema claro, .exe.
**Testes:** nenhum alterado, nenhum novo (só tela).
**Decisões pendentes:** nenhuma (informação com "i" e mais grave por linha, como aprovado).
