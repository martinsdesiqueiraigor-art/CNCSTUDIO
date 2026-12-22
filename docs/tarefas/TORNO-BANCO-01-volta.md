## TORNO-BANCO-01: relatório

**Feito:**
- S1 a S3: o torno guarda F e comprimento de corte vindos do banco; o programa grava `CORTE` e `F` na linha FERRAMENTA; o Code lê. O CAM (fresa e torno) só gera com ferramenta do banco com os dados que o Code pede. Broca de centro é lida como broca.
- S4 (imagens aprovadas pelo Igor): o banco do torno mostra F e o comprimento de corte da broca, com botões pelo Ø (2×D, 10×D, 15×D, 20×D; só 2×D na broca de centro; nada vem marcado). No CAM do torno a escolha é pelo F, o campo é "T na torre", o nome é só leitura e a barra diz o que falta.
- S5: T1 atualizada (T5 12 mm, T6 120 mm). Corrigido um erro criado pelo F no torno: o Code comparava a ferramenta do torno com o armário da fresa e mostrava um aviso falso de Ø.

**Testes:**
- Aprovados: suíte completa do Core (2.908, 2 ignorados); depois do último ajuste, só CamHandoff, BancoT01 e o teste mestre (129); build do App.
- Teste mestre (8 G-codes): verde, arquivos intactos.
- Não executados: testes de STEP; build da web (fica com a Prévia).
- Testes alterados, autorizados pelo Igor em 22/12: arquivos da T1 e T1Part; SetupReviewTests (1 linha); TornoFerr01Tests, CodeCam01Tests, ToolBankLatheMigrationTests, SetupPrograma01Tests, ToolBankB1Tests (T300 → F300). No `T1.nc` só mudam as 9 linhas FERRAMENTA. Novos: casos em BancoT01Tests.

**Limitações e pendências:**
- Trabalho de torno antigo (sem F) não gera até escolher de novo do banco.
- Ferramenta do banco sem comprimento de corte (várias do armário de exemplo da fresa) impede gerar até preencher. Nenhum valor foi inventado.
- Não testado no .exe do Windows nem a vista 3D (fotos no Linux, sem tela, 1280×720).

**Como validar:**
1. Ferramentas → banco do torno: a coluna é F; numa broca, aba Geometria, "10×D" preenche o comprimento de corte.
2. CAM torno, abrir a T1: aba Ferramenta mostra "T na torre" e "F6 no banco: …".
3. Numa operação nova, sem escolher do banco: a barra avisa e o G-code não sai.
4. Gerar a T1 e abrir no Code → Setup: T5 e T6 aparecem OK sem digitar nada.
