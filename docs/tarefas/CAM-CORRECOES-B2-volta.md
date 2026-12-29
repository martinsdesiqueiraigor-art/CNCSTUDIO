## CAM-CORRECOES-B2: relatório
Dois defeitos achados no teste do lote B2 no `.exe`. Sem ficha: o Igor deu a ordem na conversa, em 29/12/2026. Base: `dev` com o PR 401.

**Feito:**
1. **N9, "Nenhum perfil ativo" no início do CAM.** A tela era desenhada antes de o programa ligar os perfis e não se atualizava. Agora mostra o perfil ativo ao abrir.
2. **N10, "Enviar ao Code" não mostrava o programa.** Ele era carregado, mas a página Arquivo ficava por cima. Agora a página fecha. O mesmo valia para Config. e Ajuda, e para os envios do Otimizador e da Macro: corrigidos no mesmo ponto.

O modo da tela do Code (Editar, Dividida ou Simular) continua o que a pessoa deixou. Em Editar, o envio mostra o programa, sem o gráfico.

**Testes:** `CorrecoesB2ViewTests`, 4 casos na janela real do Windows. Os 4 falhavam antes e passam depois. Nenhum teste antigo mudou. O Core não mudou, por isso a suíte dele não foi rodada aqui; ela roda no CI.

**Limitações:** não testado à mão no `.exe`. Testado o envio pelo CAM; Otimizador e Macro usam a mesma função.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
