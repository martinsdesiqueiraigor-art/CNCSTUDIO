## BANCO-T-01: relatório

**Feito:**
- S1: o trabalho guarda o F do armário (só quando há); o banco é procurado pelo F, nunca pelo T; sem F, pela única ferramenta de mesmo nome e Ø. Dois F no mesmo T não geram. A linha FERRAMENTA do programa leva o F.
- S2: banco da fresa mostra F; a operação escolhe "do armário", sugere o T e mostra "T no magazine". Trocar o T na F1 não trava mais o desbaste de resto.
- S4: `samples/ferramentas-fresa/armario-exemplo.casillas-ferramentas` (12 ferramentas, "a conferir").
- S3 (Code, imagem aprovada pelo Igor em 22/12): o número do banco não é mais usado como T na fresa. O Ø vem do programa, do Setup e do CAM. No Setup, o T sem dados ganha "Do armário…" e um aviso. Na tela do Code, um aviso lista os T sem Ø (usa o padrão de 10 mm). Folha de setup e estatísticas seguem a mesma regra. Torno não muda.
- Armário obrigatório no CAM da fresa (regra do Igor em 22/12): o programa não sai enquanto houver operação sem F, ou com um F que o banco ativo não tem. A barra diz qual e leva até ela. Nome e Ø na operação viraram só leitura; T, rotação e avanços continuam editáveis. O torno fica para uma ficha própria.

**Arquivos:** `src/CncStudio.Core/Cam/` (ToolPath, CamJob, CamJobJson, CamJobInfo, CamHandoff*, ToolBank, ToolBankPick), `src/CncStudio.Core/ProgramAnalyzer.cs`, `src/CncStudio.App/` (JobView, ToolBankView, MainWindow*, Settings/AppSettings, Setup/SetupPanel e ToolsStep), testes, `tests/pecas-teste/F1/`, `samples/`.

**Testes:**
- Aprovados: suíte completa do Core depois da regra do armário (2.904, 2 ignorados, nenhuma falha); build do App.
- Reprovados: nenhum.
- Não executados: testes de STEP.
- Teste mestre (8 G-codes): verde, arquivos intactos.
- Testes alterados (autorizados pelo Igor em 22/12, com o OK do plano): ToolBankPickTests, Banco01Tests, CamHandoffBankTests, ToolBankTests, ToolBankB1Tests, AdaptiveScreenTests, CamHandoffCodeTests; `.casillas-job` e `.nc` de F1, F1-lateral e F1-unico (nos programas só mudam as linhas FERRAMENTA). F1EditTests: uma linha, autorizada no cartão de decisão. Novos: BancoT01Tests, ArmarioExemploTests.

**Limitações e pendências:**
- O aviso de T sem Ø aparece só na fresa.
- Para gerar um trabalho (inclusive o exemplo F1), o banco ativo precisa ter as ferramentas F dele.
- O Assist ainda cria ferramentas fora do armário: no CAM é preciso trocá-las antes de gerar.
- Ferramenta com Ø ou nome diferente do cadastro só avisa, como antes.
- O título do painel de propriedades só mostra o T novo ao selecionar a operação de novo.
- Não testado no .exe do Windows nem a vista 3D (fotos no Linux, sem tela, 1280×720).

**Como validar:**
1. Ferramentas → Importar banco → `armario-exemplo.casillas-ferramentas`: os números aparecem como F.
2. Abrir a F1, operação 2, trocar o "T no magazine" para 9: continua "Pronto para gerar".
3. Escolher a mesma ferramenta do armário em duas operações e dar T diferentes: gera.
4. Dar o mesmo T a duas ferramentas diferentes: aparece o erro e não gera.
5. Gerar o G-code: a linha `(FERRAMENTA T1 TOPO D16 CORTE45 F1)`.
6. No Code, abrir um programa sem Ø nas ferramentas: aparece o aviso. Em "Abrir Setup", escolher do armário e salvar: o aviso some para aquele T.
7. No CAM, abrir um trabalho novo com uma operação sem ferramenta do armário: a barra diz "escolha a ferramenta no armário" e os botões ficam desligados. Escolher do armário libera.
