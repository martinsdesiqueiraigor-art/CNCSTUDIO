# Volta DESK-BARRA-01: barra do editor em duas linhas

Base: `origin/dev` em 6b58660 · Ramo: `claude/desk-barra-01`. Ficha P, sem Core. Igor (20/12): "A barra do editor pode seguir sua recomendação" (duas linhas), depois "Ciclo pode ficar na barra editor"; só o Setup sai do editor. A imagem de referência não foi feita: a foto do resultado vai neste PR para ele aprovar, e o ajuste fica barato se ele pedir outro arranjo.

## O que mudou
- Barra do editor (`MainWindow.axaml`): linha de cima com as abas dos programas e o controle (Fanuc); linha de baixo só com as ferramentas de edição (Buscar, ◂T, T▸, Desfazer) e o ⋯ Mais. Antes tudo dividia uma linha e, em tela estreita, as abas se cortavam e o seletor sumia.
- Ciclo fica na barra do editor, na linha de baixo, depois do Desfazer (Igor, 20/12: "Ciclo pode ficar na barra editor"). F9 e a gaveta continuam iguais.
- Setup ▾ saiu da barra do editor: a barra do gráfico já tinha o mesmo botão, com os mesmos dois itens (Ferramentas e zeros, Setup de Usinagem). Foram tirados os dois botões duplicados do menu do editor e as ligações deles.

## Conferido (sem tela, T1, 1280×720; fotos em project files `desk-barra-01/fotos/`)
- Dividida e Simular com a barra nova (fotos 1 e 2).
- Botão Ciclo da barra do editor abre a gaveta de ciclos (foto 3).
- O menu ⋯ Mais fecha depois do clique num item.

## Não deu para conferir
- O .exe no Windows, com mouse e teclado de verdade.
- Escolhas de arranjo (ícones sem texto, outro lugar do Ciclo): o Igor vê no .exe do dev e diz.

## Testes alterados
Nenhum. Fatia só de tela (sem Core): a suíte do Core fica para a Prévia do dev.

## Decisões pendentes
- Nenhuma. Se a barra de baixo ainda parecer apertada, o próximo passo é só ícones com dica.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
