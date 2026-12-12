# Ficha CODE-CICLOS-01: Ajuda de programação, ciclos do torno Fanuc (Code web)
Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em ef01a78 · Ramo: ajuste-CODE-CICLOS-01 · Pasta: C:\Projetos\_worktrees\CODE-CICLOS-01
Objetivo: no Editar, o usuário escolhe um ciclo do torno Fanuc, preenche em 3 passos (cabeçalho, aproximação, ciclo) olhando um desenho com as cotas e manda o bloco completo para o programa, depois da linha do cursor.
Ler: @src/CncStudio.Core/Editing/GCodeHelp.cs (texto dos ciclos G70–G76, G90/G92/G94) · @src/CncStudio.Core/Execution/MachineExecutor.Lathe.cs (o que o simulador aceita em cada ciclo) · @src/CncStudio.Web/MainView.EditorBar.cs (barra do Editar)
Pode mexer: `src/CncStudio.Web/` (menos os arquivos protegidos); no Core, só arquivos novos em `Editing/` para os modelos dos ciclos, com teste.
Não pode mexer: o simulador e o interpretador (nenhum ciclo muda de comportamento), G-code gerado pelo CAM, formato de arquivo, desktop.
Testes autorizados a mudar: nenhum.
Referência de tela: o protótipo do Igor, project files `code-ciclos-01/prototipo-igor.html` (11/12), que vale acima de `referencia-ciclos.png`. Ajustes do Claude ao protótipo: o texto do desenho não se sobrepõe, a prévia encolhe para não cobrir os campos, e o recuo final tem campos (X e Z) em vez de X80. Z50. fixos.

Pronto quando (o Igor no celular, prévia do dev):
1. No Editar, a barra ganha o botão Ciclo. Ele abre uma folha que sobe de baixo (o código continua atrás) com a lista dos ciclos do torno Fanuc que o simulador entende: G71, G72, G70, G90, G94, G76, G92, G75 e G74. A lista é só texto (nome, uma linha e o código à direita), sem desenho, com filtros Todos, Desbaste, Rosca, Canal/Furo.
2. Tocar num ciclo abre o assistente em 3 passos: 1. Cabeçalho (ferramenta, comentário, rotação com G96/G97 conforme o ciclo, sentido M3/M4, refrigeração M8), 2. Aproximação (X e Z de segurança, recuo final opcional com X, Z e M9), 3. Ciclo (os campos do ciclo). O campo tocado acende a cota correspondente no desenho.
3. Os campos usam a unidade que o Fanuc usa (µm onde o Fanuc pede µm, como P e Q do G76), com o valor em mm embaixo, como no protótipo. Campo obrigatório vazio apaga o Inserir e diz o que falta.
4. A prévia fica fixa embaixo e mostra o texto exato que entra, com um aviso de conferência (ex.: "X de aproximação abaixo do Ø final", "rotação 0", "G97 travado para rosca").
5. "Inserir no programa" põe o bloco depois da linha do cursor, como uma só ação (um Desfazer tira tudo). As linhas novas ficam marcadas por alguns segundos.
6. No G71 e no G72 o perfil entra por uma tabela de pontos (X Ø, Z), que vira os blocos N inicial … N final (G01 entre eles) logo depois do ciclo. O G70 usa os mesmos N.
7. Todo ciclo gerado simula sem erro no próprio Code.
8. Com o cursor numa linha de ciclo que já existe, Ciclos abre o formulário preenchido com ela, e o botão vira "Atualizar no programa".
9. No PC (1280×720) o mesmo assistente abre num painel sobre o editor; nada some.

Decisões (Igor, 11/12): começar pelo Fanuc torno; CODE-NC-01 (tirar números, avanço %, rotação %) foi descartada. Formato: o de dois blocos (0i/21i), que é o que o simulador entende. G73 e G83 no torno ficam fora porque o simulador ainda não faz. O protótipo também tem MCS ISO e MCS nativo (CYC CALL 33/24): isso vai para a CODE-CICLOS-02, depois desta; o MCS ISO com G70/G71 trocados precisa de uma fonte (manual ou programa real) antes. Nada suposto: o que vem preenchido é só o último valor que a pessoa usou naquele ciclo, neste aparelho (`cc.cycle.<G>`).

## Fatias
**S1 Modelos no Core (M).** `Editing/LatheCycleTemplates`: para cada ciclo, os campos (nome, unidade, obrigatório, explicação), o cabeçalho e a aproximação comuns, a montagem do texto Fanuc e a validação (falta campo, valor fora de faixa, X de aproximação abaixo do Ø final, Z do fim depois do início, etc.). Testes: cada ciclo com valores de exemplo gera o texto esperado e passa no `ProgramAnalyzer` sem erro; µm convertido certo; campo vazio não sai no bloco.
**S2 Folha, lista e assistente (M).** Botão Ciclo na barra do Editar, a folha que sobe de baixo, a lista com filtros, os 3 passos (cabeçalho, aproximação, ciclo) com a prévia fixa e o aviso, o Inserir depois da linha do cursor numa só ação de desfazer, e a marca nas linhas novas. No PC a folha abre sobre o editor, com a mesma largura máxima de celular.
**S3 Desenhos (P).** Um desenho por ciclo (Avalonia), com a cota de cada campo; o campo tocado acende a cota em laranja. A lista fica sem desenhos.
**S4 Perfil em tabela e ler do programa (M).** Tabela de pontos do G71/G72 com N inicial e final (sugere o próximo N livre do programa, à vista no campo). Ler uma linha de ciclo existente para o formulário e "Atualizar no programa" substituindo as linhas do ciclo. Último valor usado guardado por ciclo.

## Riscos
- Dois blocos com o mesmo G (G71, G76…): ler do programa precisa achar o par certo. Se a linha do cursor for só um dos blocos, procurar o outro na linha vizinha.
- O perfil do G71 com rebaixo (tipo II) é aceito pelo simulador, mas a tabela não marca o tipo: a ficha só gera o tipo I e diz isso na tela.
- Teclado do celular cobre os campos de baixo e a prévia fixa rouba altura: com o teclado aberto a prévia encolhe para uma linha, e o formulário rola até o campo tocado.
- Siemens (CYCLE95, CYCLE97…) e fresa (G81–G83, bolsões) ficam para fichas próprias (CODE-CICLOS-02/03).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez. Fatia G vai em PR próprio.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste T1 (torno) no fim: abrir o T1, apagar o ciclo de rosca e refazer pelo assistente; a simulação tem de dar igual.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
