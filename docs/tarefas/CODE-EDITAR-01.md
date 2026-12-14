# Ficha CODE-EDITAR-01: barra de ferramentas do Editar (Code web)
Tamanho: M · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 85a936a · Ramo: ajuste-CODE-EDITAR-01 · Pasta: C:\Projetos\_worktrees\CODE-EDITAR-01
Objetivo: no celular, andar e editar programas longos sem sofrimento: barra no topo do Editar com busca, ferramenta anterior e próxima, ir para a linha, desfazer e refazer, renumerar, formatar e tamanho da fonte, mais uma rolagem larga. A barra de baixo sai.
Ler: @src/CncStudio.Web/MainView.axaml (EditorHost, EditorActions) · @src/CncStudio.Web/MainView.axaml.cs (GoToLine, Renumerar e Formatar) · @src/CncStudio.Web/EditorKeyboard.cs
Pode mexer: `src/CncStudio.Web/` (menos os arquivos protegidos); no Core, só função nova de busca e navegação, se faltar, com teste.
Não pode mexer: o texto que Renumerar e Formatar geram (o Core continua igual), G-code, formato de arquivo, desktop.
Testes autorizados a mudar: nenhum.
Referência de tela: project files `web-grafico-02/referencia-grafico-e-editar.png` (aprovada pelo Igor em 11/12, com o pedido de incluir o tamanho da fonte).

Pronto quando (o Igor no celular, prévia do dev):
1. A barra do topo do Editar rola para o lado e tem, em grupos: IR (Buscar, ◀T, T▶, Linha), EDITAR (Desfazer, Refazer, A−, A+) e NC (Renumerar, Formatar). A barra de baixo (Renumerar, Formatar, Desfazer) não existe mais no celular.
2. Buscar abre uma linha com o campo, a contagem "3 de 12", ▲▼, Trocar (um e todos) e ✕. Achar marca a linha e rola até ela. "Trocar todos" desfaz com um só Desfazer.
3. ◀T e T▶ levam à troca de ferramenta anterior e à próxima. Ao lado do nome do arquivo aparece "T3 de 9 · linha 88 de 203".
4. Linha abre um campo com o número da linha e os atalhos Início e Fim.
5. A− e A+ mudam a fonte do código de 10 a 24 (passo de 1). O tamanho fica guardado (`cc.fontsize`) e os números das linhas acompanham.
6. Rolagem larga à direita do código: arrastar a alça leva a qualquer ponto, e as marcas coloridas são as trocas de ferramenta (mesmas cores do 3D).
7. No PC (1280×720) a barra aparece em cima do código e a barra de baixo continua; nada some.

Decisões já tomadas (Igor, 11/12): barra no topo, ideia inspirada no CIMCO Edit, sem copiar o visual. Sai a barra de baixo. Tamanho da fonte incluído. Funções NC novas (tirar números, avanço %, rotação %) ficam na CODE-NC-01, e o assistente de ciclos na CODE-CICLOS-01.

## Fatias
**S1 Barra e fonte (P).** A barra com os botões que já existem (Desfazer, Refazer, Renumerar, Formatar) e A−/A+. A barra de baixo some no celular.
**S2 Buscar e Trocar (M).** A linha de busca, com contagem, ▲▼, Trocar e Trocar todos numa só ação de desfazer. Sem diferenciar maiúscula de minúscula, porque o G-code é em maiúscula. Teste no Core, se a busca e a troca ficarem lá.
**S3 Ferramentas e linhas (P).** ◀T e T▶ pelo mesmo dado das marcas do Simular (`ToolMarks`), "T3 de 9 · linha 88 de 203" e a linha com Início e Fim.
**S4 Rolagem larga (P).** Uma faixa de 30 px à direita do código, com alça arrastável e as marcas coloridas das trocas de ferramenta. A rolagem fina do AvaloniaEdit some no celular.

## Riscos
- Teclado do celular: ao abrir a busca o teclado sobe e cobre o código. A linha de busca fica em cima e o código rola até o achado acima do teclado.
- O Editar nativo (botão Editar, `editText`) é outra tela: a barra vale para o editor do app, e o nativo continua como hoje.
- Fonte grande com quebra de linha: conferir que os números das linhas e o Balão acompanham.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
