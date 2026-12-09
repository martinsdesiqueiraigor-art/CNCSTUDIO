# Ficha WEB-CEL-01: Code web no celular (o que sobrou)
Tamanho: P · Modelo: Opus
Base: origin/dev em b565559 · Ramo: claude/project-thread-f3gjkw (sessão na nuvem) · Pasta: nuvem
Objetivo: fechar os pontos do celular do plano de melhorias que ainda aparecem no dev, seguindo a imagem de referência aprovada pelo Igor.
Ler: @src/CncStudio.Web/MainView.axaml, @src/CncStudio.Web/MainView.axaml.cs
Pode mexer: src/CncStudio.Web/MainView.axaml, src/CncStudio.Web/MainView*.cs
Não pode mexer: arquivos protegidos (account.js e login ficam fora); Core; formato de arquivo; G-code; telas JS
Testes autorizados a mudar: nenhum

## Diagnóstico (web do dev publicada na nuvem, 412×860, F1/T1 do exemplo, 09/12)
Dos quatro pontos do plano (item 7), três já entraram com WEB-UI-01 (PR 250) e SIM-INICIO-01 (PR 253):
- 3D abre no mesmo passo do 2D (T1 "Completo · 64 passos" nos dois). OK.
- Painel em pílula também no 3D. OK.
- 3D enquadra a peça ao entrar. OK.
- Rodapé do gráfico em 2 linhas. OK.
Ainda aparece:
1. Aba Código: rodapé com uma linha só, cortado ("… sem pro…").
2. Aba Código: Balão e Teclado ficam por cima das últimas linhas; a última linha não sobe acima deles.
WEB-MENU-01 (Abrir com nome, menus em blocos, quebrar linhas longas) também já entrou no WEB-UI-01.

Achado fora do escopo: com o celular deitado (860×400), a janela de login não cabe e "Usar sem conta" fica fora da tela. Login é área da conta (protegida): ficha própria só com ordem do Igor.

## Plano (uma fatia)
S1. `StatusText` do rodapé quebra em até 2 linhas (igual ao `GraphStatusText`). No celular, o fim do editor ganha folga embaixo do tamanho dos botões redondos (só quando eles aparecem), para rolar a última linha acima deles.

Pronto quando (o Igor no celular, prévia do dev):
1. Na aba Código o rodapé mostra o resumo inteiro em até 2 linhas.
2. Rolando o código até o fim, a última linha fica acima do Balão e do Teclado.
3. No PC (1280×720) nada muda de lugar.
Decisões já tomadas: nenhuma.

Imagem de referência: project files `web-cel-01/referencia-celular-v1.png` (aguarda OK do Igor).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
