## CAM-FOLHA-01: relatório

**Feito:**
- S1 e S2: a folha da fresa e a do torno montadas no Core, em HTML.
- S3: botão "Folha de setup" abaixo do Validar nas duas telas.

**Arquivos:** `Core/Cam/CamSetupSheet.cs` e `CamSetupSheet.Lathe.cs` (novos); `App/Modules/CamSheetFile.cs` (novo), `CamShell.cs`, `UiKit.cs`, `JobView.axaml.cs`, `JobView.Validar.cs`, `LatheJobView.axaml.cs`, `LatheJobView.Validar.cs`; `CamFolha01Tests.cs` (novo).

**Testes:**
- Aprovados: suíte completa do Core (3.003 antes de juntar o dev, 2 pulados); build do App.
- Reprovados: nenhum.
- Não executados: testes de STEP; build da web (fica com a Prévia).
- Teste mestre (8 G-codes): verde.
- Testes alterados: nenhum.

**Limitações e pendências:**
- Material sai "não informado": o trabalho do CAM ainda não guarda material.
- O desenho da fresa usa os contornos do trabalho vistos de cima; o do torno, o perfil.
- F1 e T1 couberam em uma página A4 na impressão pelo navegador de teste.
- Não testado no .exe do Windows (a abertura do navegador só foi conferida até gravar o arquivo).

**Como validar:**
1. Abrir a F1 → Folha de setup: abre no navegador com as 13 operações.
2. Abrir a T1 → Folha de setup: folha do torno.
3. Ctrl+P → Salvar como PDF.
