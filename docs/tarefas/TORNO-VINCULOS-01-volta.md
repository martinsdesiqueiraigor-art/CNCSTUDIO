## TORNO-VINCULOS-01: relatório

**Feito:**
- S1: ordem do rápido na aproximação e na saída, na operação, no arquivo do trabalho e no programa.
- S2: prolongamento da entrada e da saída do perfil.
- S3: aba Vínculos, com os campos de entrada e saída da rosca; com cinco abas, a largura segue o nome.

**Arquivos:** `Core/Cam/Lathe.cs`, `LatheJob.cs`, `LatheJobJson.cs`, `LathePost.cs`; `App/Modules/LatheJobView.Props.cs`, `OpTabs.cs`; `TornoVinculos01Tests.cs` (novo); ficha e Volta.

**Testes:**
- Aprovados: suíte completa do Core (2.985, 2 pulados); build do App.
- Reprovados: nenhum.
- Não executados: testes de STEP; build da web (fica com a Prévia).
- Teste mestre (8 G-codes): verde.
- Testes alterados: nenhum. `T1.nc` intacto.

**Limitações e pendências:**
- A ordem escolhida vale só em torneamento, faceamento, furação e rosca (mudança em relação à ficha, aceita no plano).
- Escolher uma saída acrescenta a volta ao ponto seguro no fim da operação.
- Cada eixo sai num bloco G00 próprio, mesmo quando um deles não se move.
- Quando a saída passa do bruto, o ponto de partida do ciclo se afasta junto.
- Não testado no .exe do Windows (foto no Linux, sem tela, 1280×720) nem em máquina.

**Como validar:**
1. Abrir a T1 e gerar sem mexer: o programa é o de sempre.
2. Operação interna → Vínculos → Saída "Z, depois X": no Código NC, o retorno vira duas linhas.
3. Acabamento externo → Prolongar a saída 2: o perfil do ciclo ganha o trecho e o Validar continua sem G00 no material.
