## CAM-LOTE-01: relatório
**Feito:**
- Item 1: canto externo ou interno em pé aceita contorno. A F1 acusava contrassaída por causa de triângulos finos tortos da malha.
- Item 2: clicar numa operação da linha do tempo a seleciona, na fresa e no torno. Com mudança à espera, pergunta antes.
- Item 3: sem o Z topo, Z seguro e Z de aproximação dos valores iniciais entram juntos quando o topo é digitado na operação. Os dois painéis dizem isso.
- Item 4 (achado ao testar a etapa 7): canto em pé não oferece mais "Acabamento 3D".
- Etapa 7 (CAM-FACE3D-01) conferida no Windows. O cálculo de trajetória não mudou.

**Arquivos:**
- Core: `WallSection.cs`, `JobFromGeometry.cs`, `CamNewOpValues.cs` e `CamJobInfo.cs` (só visibilidade de `N`).
- App: `JobView.axaml.cs`, `LatheJobView.axaml.cs`, `JobView.NewOps.cs`, `JobView.Props.cs`.
- Testes: `CamLote01Tests.cs` (novo).

**Testes:**
- Aprovados: suíte inteira do Core no Windows, 3471, em cinco partes ao mesmo tempo; 2 pulados, os mesmos de antes
- Reprovados: nenhum na rodada final. Na primeira, `SimTorno01Tests.ValidarDaT1SimulaASobraDaFaceSemAlarme` falhou porque o Git do Windows baixou o arquivo com fim de linha CRLF; com LF, como no GitHub, passa
- Não executados: `CncStudio.Step.Tests` (o STEP não foi mexido)
- Teste mestre (8 G-codes): verde, sem programa de referência alterado
- Testes existentes alterados: nenhum

**Escolha do item 3:** a altura digitada é medida a partir do topo, e sem topo não há número a pôr. Por isso ela espera o topo, em vez de supor Z 0. Altura digitada na operação ganha. Depois do OK, mudar o topo não mexe mais nas outras duas.

**Conferido no .exe do Windows, com cópias das peças:**
- F1: o canto R5 cria o contorno por fora, com Z −10 a −40, e não oferece Acabamento 3D.
- F1: clicar na linha do tempo seleciona a operação; com 2 mudanças à espera abre a pergunta, e Aplicar segue para a operação clicada. T1: o clique também seleciona.
- F1: Z seguro 30 e aproximação 3 sem topo; contorno pela aresta Ø40; topo 5 dá 35 e 8; corrigido para 0, dá 30 e 3.
- Etapa 7, F2, os 5 passos: a calota abre "Superfície curva" com Acabamento 3D; Esférica Ø6, passo 0,2 e tolerância 0,002 cobrem só a calota (7:19); o Validar não acusa nada grave; somar o fundo e tirar volta aos 7:19; salva e aberta de novo, a face continua.

**Limitações e pendências:**
- A operação que espera o topo usa os valores iniciais do momento em que ele é digitado.
- O contorno criado pelo canto não foi completado com ferramenta nem simulado; o teste confere que ele é igual ao da parede reta ao lado.
- A mensagem de operação criada no Acabamento 3D continua com a marca "Erro" (já anotado na etapa 7).
- Não testado: peça em STEP, trabalho só com DXF e máquina real.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` com o armário da F1.
1. Clicar no canto externo R5 de baixo: o menu oferece "Contorno por fora", sem falar em contrassaída.
2. Clicar numa operação da linha do tempo: ela fica selecionada na árvore e nas Propriedades.
3. Valores iniciais: Z seguro 30, Z de aproximação 3, topo vazio e OK. O painel avisa que falta o topo.
4. Clicar na aresta Ø40, "Contorno por dentro", aba Alturas, Z topo 0: aparecem 30 e 3.
