# Ficha WEB-FERR-DESENHO-01: desenho realista das ferramentas no cadastro do Code web
Tamanho: M · Modelo: Opus
Base: origin/dev em 0065459 · Ramo: claude/project-thread-derpbb (sessão na nuvem) · Pasta: nuvem
Objetivo: o cadastro de ferramentas da web desenha a ferramenta como ela é (corte + suporte), com cotas fora do desenho e a conferência da geometria ao vivo; o 3D mostra as medidas do bruto.
Ler: @src/CncStudio.Web/wwwroot/tools-ui.js, @src/CncStudio.Core/Scene/LatheToolShape.cs, @src/CncStudio.Web/wwwroot/scene3d.js
Pode mexer: src/CncStudio.Web/wwwroot/tools-ui.js, src/CncStudio.Web/wwwroot/tool-drawing.js (novo), src/CncStudio.Web/wwwroot/scene3d.js, src/CncStudio.Web/MainView.Sim3D.cs, src/CncStudio.Web/Scene3DView.cs, src/CncStudio.Web/StockDimensions.cs (novo), teste novo
Não pode mexer: formato de arquivo (SetupTool fica como está), G-code, Core, desktop, arquivos protegidos
Testes autorizados a mudar: nenhum (só teste novo)
Pronto quando (o Igor na web):
1. Fresa (topo, esférica, toroidal, broca, macho, facear): desenho com o corte, a pinça/porca ER e o cone do porta-ferramenta; cotas Ø de corte, comprimento de corte, Ø e comprimento do porta-ferramenta e o balanço (corte + porta), sem texto por cima do desenho.
2. Torno (externa, interna, bedame, rosca): vista de cima com pastilha, grampo/parafuso e a peça em volta da ponta (rosca como na referência torno v2, escolhida pelo Igor em 07/12), com a ponta e o raio marcados.
3. Enquanto digita: "Geometria OK" em verde ou o erro em vermelho (as mesmas regras do Salvar, ex.: raio de canto maior que metade do Ø), com o campo errado marcado.
4. 3D: cotas do bruto (C × L × A na fresa, Ø × comprimento no torno), só quando o bruto é conhecido.
5. F1 e T1 abrem e simulam igual a antes; tela 1280×720 e celular sem corte.
Decisões já tomadas: Igor aprovou em 07/12 "Cadastro + cotas do bruto" e a rosca da referência torno v2 (project-files web-ferr-desenho-01/referencia-torno-v2.png). Nada suposto (campo vazio não vira medida no desenho, aparece "?"); desenho ilustrativo, sem cota de fabricante. Pastilha pelo código ISO (C 80°, D 55°, V 35°, T 60°, W, S, R) fica para a ficha WEB-FERR-ISO-01 (G: campo novo no SetupTool e no 3D do Core, web e desktop).

## Fatias
- S1 cadastro: desenho da fresa com pinça e cone; torno com os mesmos contornos do LatheToolShape; cotas em linha de cota; faixa "Geometria OK"/erro com o campo errado marcado.
- S2 3D: cotas do bruto no 3D (linhas three.js e rótulos HTML), com o botão "Cotas" para esconder.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
