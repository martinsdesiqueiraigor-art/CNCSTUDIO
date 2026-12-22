## DOC-PRODUTOS-01: relatório
**Feito:** documentação separada por produto e atualizada até o PR 335, aprovada pelo Igor em 22/12. Só documentos; nenhum código, teste ou G-code mudou.
- `docs/produtos/`: um arquivo por produto (Code web, Code desktop, DNC, CAM, Assist, Macro, Otimizador, Academy, Loja, Biblioteca, Calculadoras) e um índice.
- `README.md`: virou apresentação curta com links. A lista de comandos do simulador foi para `code-web.md`.
- `docs/ESTADO.md` e `docs/transicao/CAM-estado.md`: curtos, apontando para os produtos. O segundo continua no lugar porque as instruções do projeto citam esse caminho.
- `decisoes.md` e `CLAUDE.md`: repositório público, formato do `.casillas-job` pode mudar, Prévia só em alguns ramos, etapas do torno feitas.
- Menores: roteiro T1, `LEIA-ME` das peças, `supabase/README.md`, avisos de histórico, preços fora do `PLANO-ETAPA3.md`.

**Arquivos:** `README.md`, `CLAUDE.md`, `docs/`, `samples/pecas/LEIA-ME.md`, `supabase/README.md`.

**Testes:**
- Aprovados: nenhum rodado.
- Reprovados: nenhum.
- Não executados: suíte e teste mestre, porque só documentos mudaram.
- Testes alterados: nenhum.
- Conferido: links internos e caminhos citados existem; casillas.com.br/baixar/ e code.casillas.com.br respondem.

**Limitações e pendências:**
- O estado de cada produto veio do código e das Voltas, não de uso do programa.
- Os preços continuam no histórico do Git.

**Como validar:**
1. Abrir o README no ramo e clicar em cada produto.
2. Ler `code-desktop.md` e `cam.md`: conferir limites e o que falta.
3. Conferir as mudanças em `CLAUDE.md` e `decisoes.md`, que são regras.

**Complemento (22/12, depois do PR 336, com o OK do Igor):** licença do README como "todos os direitos reservados" e `docs/tarefas/MODELO.md` apagado. Fichas antigas que citam esse arquivo ficam como histórico; o modelo atual é `_MODELO.md`.
