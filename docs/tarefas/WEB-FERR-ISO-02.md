# WEB-FERR-ISO-02: pastilha do torno por listas no cadastro da web

Tamanho: M · Base: origin/dev c98b914 (merge do PR #256)
Pedido do Igor (08/12): "achei complicado colocar o código inteiro do inserto". Ele escolheu "Listas: forma, tamanho e suporte" e viu a imagem de referência (project-files web-ferr-iso-02/referencia-listas.png).
Pode mexer: src/CncStudio.Core/Scene/InsertIso.cs, src/CncStudio.Web/wwwroot/tools-ui.js, src/CncStudio.Web/wwwroot/tool-drawing.js, testes novos
Não pode mexer: G-code, pós, simulação, rosca e bedame, arquivos protegidos
Testes autorizados a mudar: nenhum (só testes novos)
Pronto quando:
1. Cadastro do torno (desbaste externo e barra interna): listas "Forma da pastilha", "Tamanho (aresta)", "Raio da ponta (mm)" e "Ângulo do suporte"; o desenho troca na hora.
2. Vazio: a lista diz o que vem do programa ("do programa: D 11 mm") e o desenho usa o programa, como na WEB-FERR-ISO-01.
3. O código completo continua aceito em "Código completo (avançado)"; código salvo antes abre com as listas no valor dele.
4. Setup antigo e os 8 G-codes não mudam.
Decisões: as listas gravam o código curto nos mesmos campos (IsoCode "D11", HolderCode "93"); o Core lê os dois formatos. A espessura da pastilha curta é a típica do tamanho, só para o desenho. O raio continua sendo o "Raio da ponta" que a simulação usa.

## Fatias
- S1 Core: `InsertIso.Parse` aceita "D11" e `HolderApproach` aceita o ângulo ("93", "107.5"; 30° a 120°). Testes: código curto, inválidos, ângulo, mesmo desenho que o código completo.
- S2 Web: listas no cadastro, código completo em "avançado", legenda com o código curto.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
