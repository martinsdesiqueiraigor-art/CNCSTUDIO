## AVISOS-01: relatório
**Feito:**
- S1 (Core, .exe e web): novo nível "informação" (`DiagnosticSeverity.Info`). O G28/G30 ("não é desenhado") passou a ser informação e não conta como aviso. Na web, o botão mostra "N informações" em azul quando não há erro nem aviso. Na lista do .exe, a linha aparece como INFO.
- S2 (Core, .exe e web): o "G00 com a ferramenta abaixo de Z0" deixa de aparecer quando o G00 passa fora do bruto do comentário BRUTO, contando o raio da ferramenta. Sem bruto no comentário, ou com eixo rotativo girando a peça, o aviso continua como antes.
- S3 (web): o 3D da web já marcava os G00 no material com um botão "⚠ N". Agora o botão diz "⚠ N G00". Na barra recolhida, a informação também conta para mostrar o botão.
- S4 (Core, .exe e web): a simulação do torno pega da linha FERRAMENTA os T que o setup não tem: bedame com a largura L, rosca, barra interna e o raio da ponta. As brocas ficam fora, porque o corte delas já vem do diâmetro da análise. O setup salvo continua mandando. Com isso, a T1 sem setup dá "1 G00 no material" (T8, linha 162) no .exe e na web.
- Resultado na F1: 0 avisos, 9 informações (os `G91 G28 Z0`). Antes eram 13 avisos.

**Arquivos:** src/CncStudio.Core/Parsing/ParseDiagnostic.cs, src/CncStudio.Core/ProgramAnalyzer.cs, src/CncStudio.Core/Execution/MachineExecutor.cs, src/CncStudio.Core/Setup/SetupBinding.cs, src/CncStudio.App/MainWindow.axaml.cs, src/CncStudio.Web/MainView.axaml(.cs), src/CncStudio.Web/MainView.Sim3D.cs, src/CncStudio.Web/DiagnosticRenderer.cs, tests/CncStudio.Core.Tests/Avisos01Tests.cs, docs/tarefas/AVISOS-01.md

**Testes:**
- Aprovados: suíte do Core inteira, uma vez no portão de S1+S2 (2476 aprovados, 2 pulados). Rodada de novo com a S4: só o teste autorizado reprovou, e passou depois do ajuste (filtro WebFerrIso01, Avisos01, T1 e teste mestre: 69 aprovados). Testes novos em `Avisos01Tests` (9).
- Reprovados: nenhum
- Não executados: tests/CncStudio.Step.Tests (o STEP não mudou).
- Teste mestre (8 G-codes): verde (dentro da suíte).
- Testes alterados: `WebFerrIso01Tests.T1SemSetupRecebeDCMTEVCMTDoCabecalho`. Antes exigia que bedame, rosca e barra interna não entrassem no setup da simulação. Agora exige que entrem, e as brocas continuam fora. Autorizado pelo Igor no fio do projeto em 09/12.
- Builds: Core, App (.exe no Linux) e Web compilam sem erro.

**Limitações e pendências:**
- S4 muda o corte da simulação do torno no .exe e na web quando o setup não tem o T: bedame e barra interna agora cortam com a forma do tipo, e não mais como ponta de desbaste.
- O alerta da T1 no .exe é verdadeiro para a ferramenta cadastrada. O T8 "Bedame de face" é bedame externo (lâmina radial), e o `G00 X27. Z2.` da linha 162 encosta na face. Na nuvem deu 1 alerta, não 2. Achado para ficha própria: o CAM gera canal de face com bedame radial.
- O S2 usa o bruto do comentário BRUTO. Com "Outro bruto" no setup, vale o comentário para esse aviso.
- A web não abriu no Chromium da nuvem nesta sessão (ficou em "Carregando..." mesmo com a publicação nativa). A tela não foi conferida aqui: conferir na prévia.

**Como validar:**
1. Na prévia (dev.casillas-code.pages.dev), Code > Exemplos > Peças de teste > F1.
2. O botão de problemas deve mostrar "9 informações" em azul, sem avisos. O rodapé deve dizer "sem problemas".
3. Tocar no botão: os cartões dizem "Informação 1 de 9 · linha 15" (G28).
4. No .exe, abrir a F1.nc: "0 erros · 0 avisos"; a lista mostra INFO nas linhas do G28.
5. T1 sem setup salvo: no 3D da web aparece "⚠ 1 G00", e no .exe "⚠ 1 G00 no material", os dois na linha 162 (T8).
