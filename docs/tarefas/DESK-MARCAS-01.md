# Ficha DESK-MARCAS-01: marcas de erro e aviso no editor do desktop
Tamanho: M · Modelo: Sonnet com Plan Mode (só tela, sem Core)
Base: origin/dev · Ramo: claude/desk-marcas-01
Objetivo: erros, avisos e informações aparecem no próprio editor, sem abrir a lista. Só desktop (o web fica como está).
Ler: `Highlighting/LineMotionRenderer.cs` (como o editor já desenha por linha), `MainWindow.Problems.cs` (cartão do PR 328), `MainWindow.axaml.cs` (`RefreshDiagnostics`)
Pode mexer: `src/CncStudio.App/Highlighting/`, `MainWindow*.cs`, tema (`App.axaml`: cores já existem, `ErrorBrush`)
Não pode mexer: Core, web, testes existentes
Testes autorizados a mudar: nenhum
Imagem de referência: `desk-marcas-01/referencia-marcas.png` (aguarda OK do Igor)

## Proposta (o que a imagem mostra)
Por linha com problema, na ordem de gravidade (erro > aviso > informação) quando a linha tem mais de um:
1. **Ícone na margem** (esquerda do número): círculo vermelho = erro, triângulo amarelo = aviso, "i" azul = informação.
2. **Número da linha** na cor do problema, em negrito.
3. **Sublinhado ponteado** só no trecho (coluna e tamanho que o diagnóstico já traz); sem coluna, a linha inteira.
4. **Tooltip** ao passar o mouse na linha: "Aviso · linha 17" e a mensagem.
5. **Clique no ícone** abre o cartão do PR 328 naquele problema (Anterior/Próximo).
6. Não pintar a linha toda (a linha do simulador e a seleção do cartão já usam fundo).

7. **Recuo do texto (pedido do Igor):** espaço entre a margem (número da linha e ícones) e o início do texto, hoje muito colado. Proposta: 12 px de recuo fixo (`TextView` com margem à esquerda, ou coluna vazia depois do número), igual para toda linha e sem mexer na coluna do texto (a seleção e o clique por coluna continuam certos).

## Por que assim
Cor sozinha não basta (daltonismo e tema claro): ícone com forma diferente e sublinhado. É o padrão dos editores de código, e o Igor já conhece o cartão. Reaproveita o desenho por linha do editor (um desenhista de fundo, como o do movimento da linha) e uma margem pequena à esquerda.

## Fatias
- **S1** margem com ícones + número colorido (cores do tema, claro e escuro).
- **S2** sublinhado ponteado no trecho.
- **S0** recuo do texto (7), antes das marcas, para a margem já nascer com o espaço.
- **S3** tooltip e clique no ícone abrindo o cartão.
S0 (recuo) vem primeiro. Cada uma é um commit; foto headless só da F1 com um aviso provocado (ou o MCS do print do Igor).

## Pronto quando (o Igor no .exe)
1. Programa com aviso mostra triângulo amarelo e número amarelo na linha, e sublinhado no trecho.
2. Erro mostra círculo vermelho; informação (G28) mostra "i" azul.
3. Passar o mouse mostra a mensagem; clicar no ícone abre o cartão naquele problema.
4. O texto tem um respiro visível depois do número e do ícone; clicar e selecionar continuam na coluna certa.
5. Corrigir a linha faz a marca sumir sozinha; programa de 6 mil linhas não trava ao rolar.

## Decisões abertas para o Igor
- Informações (G28/G30) com ícone "i" ou sem marca? Recomendo com "i", discreto.
- Mais de um problema na mesma linha: mostra o mais grave e o cartão lista os demais? Recomendo sim.

## Como trabalhar
- Compilar só o App e rodar só os testes da área; sem Core mexido, sem suíte completa (fica na Prévia do dev).
- Um commit por fatia; foto só F1, 1280×720.
- Teste existente só muda se a ficha listar: nenhum.
- `dev` não muda sem ordem do Igor: PR rascunho. Volta em `docs/tarefas/DESK-MARCAS-01-volta.md`.
