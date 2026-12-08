<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoKK1zzQLZ2bzTbQj1pkvKtw)_

## SETUP-PROGRAMA-01: relatório
**Feito:** pedido do Igor (08/12), plano aprovado no cartão ("Aprovar as duas partes"):
- S1 Core (`ProgramSetupHeader`, novo): `Detect` lista os T que o programa chama (pelas trocas da trajetória) e os do cabeçalho, com o comentário da linha que chama o T; tipo e medidas só do cabeçalho FERRAMENTA (sem ele, sem tipo: nada suposto). `Write` escreve a marca "SETUP DO CASILLAS CODE", BRUTO e uma linha FERRAMENTA por ferramenta, logo depois do % / O…, no formato do CAM; linhas de cabeçalho antigas saem antes (escrever de novo troca). Fanuc com parênteses, Siemens com ";". Pastilha das listas sai como PASTILHA-D11; suporte como SUP 93. `CamHandoffProgram.Read` aceita a marca do setup como a do CAM, lê PASTILHA-D11 e procura o G18 sem contar as linhas só de comentário.
- S2 Web: Setup > ferramentas já abre com os T do programa que o setup não tem, marcados "do programa (comentário)". Sem tipo, o contador avisa e a ferramenta não é salva. Caixa "Escrever bruto e ferramentas no início do programa ao salvar": troca o texto do editor numa ação só do Desfazer.

**Arquivos:** src/CncStudio.Core/Setup/ProgramSetupHeader.cs (novo), src/CncStudio.Core/Cam/CamHandoffProgram.cs, src/CncStudio.Web/MainView.Setup.cs, src/CncStudio.Web/wwwroot/setup-ui.js, src/CncStudio.Web/wwwroot/tools-ui.js, tests/CncStudio.Core.Tests/SetupPrograma01Tests.cs (novo)

**Testes:**
- Aprovados: suíte do Core 2.470 aprovados, 2 ignorados (já eram); inclui `SetupPrograma01Tests` (8 novos: detectar sem e com cabeçalho, escrever fresa e torno, ler de volta, escrever de novo sem duplicar, Siemens, CRLF, bruto deitado) e o teste mestre. Build da web e do App: 0 erros.
- Reprovados: nenhum
- Não executados: suíte completa da .sln (fica com a Prévia).
- Teste mestre (8 G-codes): verde (dentro da suíte do Core). G-code gerado pelo CAM não muda.
- Testes alterados: nenhum.

**Conferido na nuvem:** web publicada no Chromium 1280×720, sem conta. Programa sem setup (placa.nc com T1 e T3): o setup listou "T1 · do programa (FRESA TOPO D10)" e "T3 · do programa (BROCA D8.5)" sem tipo; escolhidos fresa e broca, com a caixa marcada, Salvar escreveu no programa (SETUP DO CASILLAS CODE…), (BRUTO 74 X 54 X 17 EM X-12 Y-12 Z-17), (FERRAMENTA T1 TOPO D10 CORTE20) e (FERRAMENTA T3 BROCA D8.5 ANG118 CORTE40). Fotos em /mnt/project-files/setup-programa-01/.

**Limitações e pendências:**
- O desktop ainda não tem a caixa (o setup do .exe é outra tela); ele já lê o cabeçalho escrito pela web.
- Lado (DIR/ESQ) e referência da pastilha não existem no setup, então não saem no cabeçalho escrito por ele.
- Bruto deitado (cilindro em X ou Y) e sextavado não têm linha BRUTO no formato do CAM: ficam de fora.

**Como validar:**
1. Na prévia, abrir um programa sem setup que chama T1 e T3.
2. Setup > ferramentas: T1 e T3 já aparecem "do programa", com o comentário.
3. Escolher o tipo e as medidas, marcar "Escrever bruto e ferramentas no início do programa ao salvar" e salvar.
4. O programa ganha as linhas BRUTO e FERRAMENTA depois do O; Desfazer volta.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvWZcbFm5MLptMufbF
