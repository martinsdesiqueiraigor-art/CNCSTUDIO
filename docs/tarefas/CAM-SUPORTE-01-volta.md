## CAM-SUPORTE-01: relatório

**Feito:**
- S1: campo "Balanço (fora do porta)" no banco da fresa e no arquivo do banco (só grava quando informado).
- S2: o porta é conferido contra o material, operação por operação, junto com o corte.
- S3: o Validar mostra ✓, "encosta no material: op. N" com "Ir ao campo", ou "não conferido" dizendo o que falta e em quais F.

**Arquivos:** `Core/Cam/ToolBank.cs`, `ToolBankJson.cs`, `CamStockTimeline.cs`, `CamStockTimeline.Holder.cs` (novo), `CamJobValidation.cs`; `App/Modules/ToolBankView.cs`, `JobView.Validar.cs`; `CamSuporte01Tests.cs` (novo); ficha e Volta.

**Testes:**
- Aprovados: suíte completa do Core, 2.966 (2 pulados), já com o dev atual; build do App.
- Reprovados: nenhum no final. Uma versão do texto da linha quebrou um teste existente; voltei ao texto antigo.
- Teste mestre (8 G-codes): verde, arquivos intactos.
- Não executados: testes de STEP; build da web (fica com a Prévia).
- Testes existentes alterados: nenhum. Novos: `CamSuporte01Tests`.

**Limitações e pendências:**
- A conferência usa o bruto por operação (grade de alturas): indicativo, nunca garantia. Desligado, ou com a peça girada, fica "não conferido".
- O porta é um cilindro do Ø informado; o comprimento do porta não entra, e nada acima dele é conferido.
- Morsa, grampos e haste da ferramenta não entram.
- A F1 não tem as medidas: mostra "não conferido". O aviso foi conferido com balanço curto só numa cópia do banco.
- Não testado no .exe do Windows nem a vista 3D (fotos no Linux, sem tela, 1280×720).

**Como validar:**
1. Ferramentas → banco da F1 → F1 → Geometria: preencher Ø do porta 50 e balanço 60; repetir nas outras. No Validar da F1: "Porta-ferramenta não encosta no material".
2. Trocar o balanço da F1 para 10: o Validar acusa as operações que descem mais que isso, com "Ir ao campo".
3. Apagar um balanço: "não conferido", com o F.
