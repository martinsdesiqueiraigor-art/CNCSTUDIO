## AVISOS-01: relatório
**Feito:**
- S1 (Core, .exe e web): novo nível "informação" (`DiagnosticSeverity.Info`). O G28/G30 ("não é desenhado") passou a ser informação e não conta como aviso. Na web, o botão mostra "N informações" em azul quando não há erro nem aviso. Na lista do .exe, a linha aparece como INFO.
- S2 (Core, .exe e web): o "G00 com a ferramenta abaixo de Z0" deixa de aparecer quando o G00 passa fora do bruto do comentário BRUTO, contando o raio da ferramenta. Sem bruto no comentário, ou com eixo rotativo girando a peça, o aviso continua como antes.
- S3 (web): o 3D da web já marcava os G00 no material com um botão "⚠ N". Agora o botão diz "⚠ N G00". Na barra recolhida, a informação também conta para mostrar o botão.
- Resultado na F1: 0 avisos, 9 informações (os `G91 G28 Z0`). Antes eram 13 avisos.

**Arquivos:** src/CncStudio.Core/Parsing/ParseDiagnostic.cs, src/CncStudio.Core/ProgramAnalyzer.cs, src/CncStudio.Core/Execution/MachineExecutor.cs, src/CncStudio.App/MainWindow.axaml.cs, src/CncStudio.Web/MainView.axaml(.cs), src/CncStudio.Web/MainView.Sim3D.cs, src/CncStudio.Web/DiagnosticRenderer.cs, tests/CncStudio.Core.Tests/Avisos01Tests.cs, docs/tarefas/AVISOS-01.md

**Testes:**
- Aprovados: suíte do Core inteira, uma vez no portão de S1+S2 (2476 aprovados, 2 pulados). Testes novos em `Avisos01Tests` (6).
- Reprovados: nenhum
- Não executados: tests/CncStudio.Step.Tests (o STEP não mudou).
- Teste mestre (8 G-codes): verde (dentro da suíte).
- Testes alterados: nenhum.
- Builds: Core, App (.exe no Linux) e Web compilam sem erro.

**Limitações e pendências:**
- S4 ficou fora deste PR. Ela faz a simulação pegar do cabeçalho do programa os T de torno que o setup não tem (bedame com a largura, rosca, barra interna). Está pronta, mas muda o teste `WebFerrIso01Tests.T1SemSetupRecebeDCMTEVCMTDoCabecalho`, que hoje exige que bedame, rosca e barra não entrem. Espera a autorização do Igor.
- O alerta da T1 no .exe é verdadeiro para a ferramenta cadastrada. O T8 "Bedame de face" é bedame externo (lâmina radial), e o `G00 X27. Z2.` da linha 162 encosta na face. Na nuvem deu 1 alerta, não 2. Achado para ficha própria: o CAM gera canal de face com bedame radial.
- O S2 usa o bruto do comentário BRUTO. Com "Outro bruto" no setup, vale o comentário para esse aviso.
- A web não abriu no Chromium da nuvem nesta sessão (ficou em "Carregando..." mesmo com a publicação nativa). A tela não foi conferida aqui: conferir na prévia.

**Como validar:**
1. Na prévia (dev.casillas-code.pages.dev), Code > Exemplos > Peças de teste > F1.
2. O botão de problemas deve mostrar "9 informações" em azul, sem avisos. O rodapé deve dizer "sem problemas".
3. Tocar no botão: os cartões dizem "Informação 1 de 9 · linha 15" (G28).
4. No .exe, abrir a F1.nc: "0 erros · 0 avisos"; a lista mostra INFO nas linhas do G28.
5. T1 no 3D da web: com as ferramentas do setup iguais às do .exe, o botão "⚠ 1 G00" aparece igual ao "⚠ 1 G00 no material" do .exe.
