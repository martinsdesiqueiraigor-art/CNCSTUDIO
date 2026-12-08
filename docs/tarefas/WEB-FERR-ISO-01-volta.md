<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoKK1zzQLZ2bzTbQj1pkvKtw)_

## WEB-FERR-ISO-01: relatório
**Feito:**
- S1 Core: `InsertIso` lê o código da pastilha (forma C, D, K, R, S, T, V, W; aresta, espessura e raio) e o κ do suporte pelo estilo (J 93°, L 95°, N 63°...). `SetupTool.IsoCode` e `HolderCode` são opcionais (até 40 caracteres, ausente não grava). `LatheToolShape.Of` desenha a pastilha do código com a cabeça do suporte atrás dela; sem código fica a pastilha 80° de hoje. O 3D do desktop e da web usa o mesmo desenho (parafuso no centro para pastilha ISO, grampo só na de 80°).
- S2 Programa e banco: `SetupBinding.ProgramFirst` completa os códigos de cada T de torneamento pelo cabeçalho do programa (FERRAMENTA ... SUP ...) quando o setup não tem; o que o setup tem manda. `LatheSetupTools` passa os códigos do banco do desktop.
- S3 Web: campos "Código ISO da pastilha (opcional)" e "Código do suporte (opcional)" no cadastro (só desbaste externo e interno). Vazio mostra o código do programa como dica e o desenho já usa ele. Código não reconhecido: faixa amarela e o desenho de antes. A legenda diz o raio do código, mas a simulação continua com o "Raio da ponta" (nada suposto).

**Arquivos:** src/CncStudio.Core/Scene/InsertIso.cs (novo), src/CncStudio.Core/Scene/LatheToolShape.cs, src/CncStudio.Core/Scene/SceneMeshes.cs, src/CncStudio.Core/Setup/MachiningSetup.cs, src/CncStudio.Core/Setup/SetupBinding.cs, src/CncStudio.Core/Cam/ToolBankLookup.cs, src/CncStudio.Web/MainView.Setup.cs, src/CncStudio.Web/wwwroot/tools-ui.js, src/CncStudio.Web/wwwroot/tool-drawing.js, src/CncStudio.Web/wwwroot/setup-ui.js, tests/CncStudio.Core.Tests/WebFerrIso01Tests.cs (novo), docs/tarefas/WEB-FERR-ISO-01.md

**Testes:**
- Aprovados: suíte do Core depois da S2: 2.445 aprovados, 2 ignorados (já eram). Inclui `WebFerrIso01Tests` (novos) e o teste mestre. Build da web: 0 erros, 0 avisos.
- Reprovados: nenhum
- Não executados: suíte completa da .sln (fica com a Prévia).
- Teste mestre (8 G-codes): verde (dentro da suíte do Core).
- Testes alterados: nenhum (só testes novos).

**Conferido na nuvem:** cadastro da web no Chromium: T1 vazia mostra DCMT 55° com suporte SDJCR (κ 93°) vindos do programa; T2 com VCMT160404/SVJCR2525M16 mostra a 35°; "XYZ" dá o aviso amarelo e a pastilha 80°. Web publicada e aberta sem conta com o T1.nc: abre e mostra o bruto no 3D. Fotos em /mnt/project-files/web-ferr-iso-01/ (fora do repositório).

**Limitações e pendências:**
- Não conferi a pastilha nova no 3D andando (web pede conta para simular; o 3D do desktop sai em branco sem placa de vídeo). As malhas têm teste no Core, mas a conferência visual fica com o Igor.
- Desktop: os códigos chegam pelo cabeçalho do programa e pelo banco de ferramentas; o cadastro do setup do desktop não ganhou os dois campos (não estava no plano).
- Bedame e rosca não mudam (fora do escopo).

**Como validar:**
1. Na prévia da web, abrir tests/pecas-teste/T1/T1.nc e ir ao 3D: na T1 a pastilha é rômbica 55° (DCMT), na T2 a 35° (VCMT), presas por parafuso.
2. Setup > ferramentas, T1: os campos de código vêm vazios com a dica "do programa: DCMT11T308"; o desenho mostra a DCMT com o suporte SDJCR.
3. Digitar outro código (ex.: CNMG120408): o desenho troca na hora para a 80° rômbica. Digitar "XYZ": faixa amarela, desenho padrão.
4. No .exe, abrir o T1.nc e conferir no 2D/3D a mesma pastilha.
5. Abrir um setup antigo: desenha como antes, sem os campos gravados.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvWZcbFm5MLptMufbF
