# Volta DESK-ESTAT-01: estatísticas no estilo novo (imagem 08)

Base: `origin/dev` em 0fef462 · Ramo: `claude/desk-estat-01`. Ficha P da DESK-NOVO-01. O Comparar (imagem 09) ficou fora: veja "Decisões pendentes".

## O que mudou, por fatia
- **S1 Core** (`Statistics/OperationStatistics.cs`):
  - `OperationTimes.Compute(texto, trajetória, rápido)` dá o tempo por operação. Cada comentário de linha inteira, `(...)` ou `;...`, abre uma operação até o próximo comentário.
  - Os comentários do cabeçalho (bruto, ferramentas, zero) não contam. Entra só o comentário mais próximo acima da primeira chamada de ferramenta (T) e todos os de depois.
  - A conta de tempo é a mesma de `ProgramStatistics` (corte, rápido, espera). Comentário sem movimento aparece com 0:00. Sem comentário, não há operação (nada suposto).
  - Teste novo: `DeskEstat01Tests` (3 casos).
- **S2 Tela** (`Views/StatisticsPanel`, `MainWindow.axaml`, `MainWindow.Ribbon.cs`):
  - Quatro cartões: Tempo estimado, Percurso, Ferramentas e Limites do corte.
  - Por ferramenta: T com a cor da simulação, nome do banco (sem nome cadastrado, mostra o Ø), tempo com barra e corte em mm. A linha clicável vai ao primeiro uso no editor.
  - Por operação (comentários): nome, T, tempo e linha; o clique vai à linha.
  - A tabela de antes (Ø, 1ª linha, avanço, Z mín., distâncias e limites) continua, recolhida em "Detalhes por ferramenta e limites". Nada de informação foi tirado.
  - Abas Gráfico | Estatísticas | Comparar no topo do painel, mais Copiar (resumo em texto) e Folha de setup (PDF). O botão Comparar abre o mesmo comparador de antes. O botão "← Voltar ao gráfico" saiu, porque a aba Gráfico faz isso.

## Conferido (sem tela, F1, 1280×720; fotos em project files `desk-estat-01/fotos/`)
- F1: 6 ferramentas e 13 operações; Tempo 12 min 29 s, igual à imagem 08. O clique numa operação e a tabela de detalhes aparecem nas fotos.
- T1: 10 operações (FACEAR, DESBASTE EXTERNO… SANGRAR), no texto do resumo.
- Suíte do Core uma vez: 2864 ok, 2 pulados.

## Não deu para conferir
- O .exe no Windows: clique nas linhas com o mouse, Copiar na área de transferência e a Folha de setup abrindo o navegador.
- Os tempos por operação do F1 (ex.: FACEAR TOPO 0:39) diferem um pouco da imagem 08 (0:41): a imagem era um desenho e a conta aqui é a do Core.

## Testes alterados
Nenhum. Só o teste novo `DeskEstat01Tests`.

## Decisões pendentes
- Comparar (imagem 09) dentro do painel, no lugar da janela: ficha própria (M), se o Igor quiser.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
