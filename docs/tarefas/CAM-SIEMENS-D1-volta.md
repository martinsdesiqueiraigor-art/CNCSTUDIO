## CAM-SIEMENS-D1: relatório

**Feito:** na fresa Siemens a troca de ferramenta sai com `D1` (antes, o número do T). Vale para o CAM desktop, as operações 3D e o CAM rápido da web.

**Arquivos:** `Core/Cam/CamPost.cs`; `CamPostTests.cs`; `CamSiemensD1Tests.cs` (novo); 2 referências; ficha e Volta.

**Testes:**
- Aprovados: suíte completa do Core (2.999, 2 pulados).
- Reprovados: nenhum.
- Não executados: testes de STEP; build da web (fica com a Prévia).
- Teste mestre (8 G-codes): verde, com as 2 referências autorizadas atualizadas.
- Testes alterados (autorizados na ficha): `NomeDaFerramentaSaiNoComentario` espera `D1`; `fresa-bloco-siemens.nc` e `fresa-texto-cilindro.nc`, uma linha cada (`D2 ; FRESA D6` virou `D1 ; FRESA D6`).

**Limitações e pendências:** não há campo para escolher outro D. Não testado em máquina Siemens.

**Como validar:** abrir um trabalho da fresa em Siemens com duas ou mais ferramentas, gerar e procurar as trocas: todas saem com `D1`.
