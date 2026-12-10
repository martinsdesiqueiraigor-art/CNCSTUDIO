## TORNO-BEDAME-FACE-01: relatório
**Feito:**
- S1: tipo novo "Bedame de face" (`bedame-face`) no banco de torno, no setup do .exe e da web, na linha FERRAMENTA (`BEDAME-FACE L3`) e no desenho da ferramenta (3D, 2D do .exe e cadastro da web): lâmina paralela a Z, largura no raio, do X programado para dentro. Tipo no fim da lista: os códigos de sempre não mudam e banco antigo abre igual.
- S2: a barra do torno guarda um vão anelar por fatia. O bedame de face corta o anel `X/2 − L` a `X/2`; o anel que encosta no externo ou no furo vira corte normal. Rápido no anel já aberto não acusa; rápido em material acusa como antes. Malha 3D (.exe e web) e perfil 2D do .exe desenham o canal.
- S3: canal de face com ferramenta do banco que não é bedame de face mostra "Conferir" no console e na aba Ferramenta. Não bloqueia gerar; ferramenta sem tipo (trabalho antigo) não avisa.
- S4: T8 da T1 virou bedame de face; `T1.nc` muda só a linha `(FERRAMENTA T8 ...)`. A T1 simula sem rápido no material e o 3D mostra o anel Ø21–27 na face, com o furo Ø18 inteiro.

**Arquivos:** src/CncStudio.Core/Cam/ToolBank.cs, ToolBankPick.cs, src/CncStudio.Core/Setup/MachiningSetup.cs, ProgramSetupHeader.cs, src/CncStudio.Core/Scene/LatheToolShape.cs, SceneMeshes.cs, src/CncStudio.Core/Simulation/TurningStock.cs, TurningSimulator.cs, src/CncStudio.Core/Rendering/LatheSolidRenderer.cs, src/CncStudio.App/Graphics/GraphicsFrame.cs, GraphicsPanel.axaml.cs, GraphicsView.cs, src/CncStudio.App/Modules/ToolBankView.cs, LatheJobView.axaml.cs, LatheJobView.Props.cs, src/CncStudio.App/Dialogs/MachineSettingsDialog.axaml.cs, src/CncStudio.Web/wwwroot/tool-drawing.js, tools-ui.js, tests/pecas-teste/T1/ (3 arquivos), tests/CncStudio.Core.Tests/TornoBedameFace01Tests.cs (novo), PecasTeste/T1Part.cs, Avisos01Tests.cs, docs/testes/T1-roteiro.md

**Testes:**
- Aprovados: suíte do Core inteira uma vez no portão (2492 aprovados, 2 pulados), com o teste mestre e as peças F1/T1. Novos: `TornoBedameFace01Tests` (14: tipo, cabeçalho, forma, aviso, vão anelar, cópia, malha) e `Avisos01Tests.T1ComBedameRadialNoCanalDeFaceAindaAchaOG00`.
- Reprovados: nenhum
- Não executados: tests/CncStudio.Step.Tests (o STEP não mudou).
- Teste mestre (8 G-codes): verde, sem mudança (nenhum usa canal de face).
- Testes alterados (autorizados pelo Igor no fio do projeto em 09/12: arquivos e testes da T1 que conferem o T8 e o alerta):
  - `tests/pecas-teste/T1/T1.nc`, `T1.casillas-ferramentas`, `T1.casillas-job`: T8 `bedame-externo` → `bedame-face` (regravados com `T1_REGRAVAR=1`).
  - `PecasTeste/T1Part.Bank()`: T8 com `BankToolType.PartFace`.
  - `Avisos01Tests.T1SemSetupRecebeBedameRoscaEBarraDoCabecalho`: o T8 do cabeçalho agora é `ToolKind.PartFace`.
  - `Avisos01Tests.T1SimuladaPeloProgramaAchaOG00DoCanalDeFace` → `T1SimuladaPeloProgramaNaoAchaG00NoMaterial`: antes exigia 1 rápido na linha 162; agora exige nenhum. O caso antigo continua coberto pelo teste novo com o T8 radial no setup.
- Builds: solução em Release sem erro e sem aviso. JS da web conferido com `node --check` e o desenho do bedame de face renderizado.

**Limitações e pendências:**
- Um vão por fatia: dois canais de face no mesmo Z viram um só anel (do menor ao maior raio).
- Corte radial com vão escolhe a borda mais perto (externo, furo ou vão): um torneamento externo que desce até dentro do canal pode sair diferente do real. Para a T1 não acontece.
- Decisão do cartão "canal anelar de verdade x só tirar o alerta": segui a recomendada (anel de verdade) enquanto a resposta não chegava.
- Não conferido: 3D do .exe (OpenGL) e a web publicada; conferido só o desenho por CPU do mesmo Core (foto em `bedame-face-01/T1-canal-de-face-3d.png`). O suporte `MGEHR 2525-3` do T8 ficou como estava.

**Como validar:**
1. .exe: CAM → Torno → abrir `T1.casillas-job` e importar `T1.casillas-ferramentas`. T8 aparece como "Bedame de face"; Código NC linha 15 = `(FERRAMENTA T8 BEDAME-FACE L3 ...)`.
2. Enviar ao Code → ⏭ (fim) → 3D: canal anelar Ø21–27 na face, furo Ø18 inteiro, e nenhum "G00 no material" na linha 162.
3. No banco, troque o T8 para "Bedame externo", escolha de novo na operação 9: o console mostra "Conferir: Canal de face com T8 (Bedame externo)...".
4. Web (prévia): Ferramentas → nova → "Torno · Bedame de face" mostra a lâmina deitada no canal; a T1 de Exemplos simula sem "⚠ G00".
