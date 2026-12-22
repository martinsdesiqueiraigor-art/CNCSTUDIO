## BANCO-T-01: relatório

**Feito:**
- S1: o trabalho guarda o F do armário (só quando há); o banco é procurado pelo F, nunca pelo T; sem F, pela única ferramenta de mesmo nome e Ø. Dois F no mesmo T não geram. A linha FERRAMENTA do programa leva o F.
- S2: banco da fresa mostra F; a operação escolhe "do armário", sugere o T e mostra "T no magazine". Trocar o T na F1 não trava mais o desbaste de resto.
- S4: `samples/ferramentas-fresa/armario-exemplo.casillas-ferramentas` (12 ferramentas, "a conferir").
- **S3 (Code) não começou:** espera a aprovação da imagem da tela do Setup.

**Arquivos:** `src/CncStudio.Core/Cam/` (ToolPath, CamJob, CamJobJson, CamJobInfo, CamHandoff*, ToolBank, ToolBankPick), `src/CncStudio.App/` (JobView, ToolBankView, MainWindow.CamHandoff), testes, `tests/pecas-teste/F1/`, `samples/`.

**Testes:**
- Aprovados: suíte do Core (2.900 na última rodada completa; a única falha, uma linha de F1EditTests, foi corrigida e rodada de novo), mais o teste do armário de exemplo.
- Reprovados: nenhum.
- Não executados: suíte completa depois da correção e do armário de exemplo (fica com a Prévia); testes de STEP.
- Teste mestre (8 G-codes): verde, arquivos intactos.
- Testes alterados (autorizados pelo Igor em 22/12, com o OK do plano): ToolBankPickTests, Banco01Tests, CamHandoffBankTests, ToolBankTests, ToolBankB1Tests, AdaptiveScreenTests, CamHandoffCodeTests; `.casillas-job` e `.nc` de F1, F1-lateral e F1-unico (nos programas só mudam as linhas FERRAMENTA). F1EditTests: uma linha, autorizada no cartão de decisão. Novos: BancoT01Tests, ArmarioExemploTests.

**Limitações e pendências:**
- Enquanto a S3 não entra, o Code ainda usa o número do banco como T quando o programa não traz o Ø.
- O título do painel de propriedades só mostra o T novo ao selecionar a operação de novo.
- Não testado no .exe do Windows nem a vista 3D (fotos no Linux, sem tela, 1280×720).

**Como validar:**
1. Ferramentas → Importar banco → `armario-exemplo.casillas-ferramentas`: os números aparecem como F.
2. Abrir a F1, operação 2, trocar o "T no magazine" para 9: continua "Pronto para gerar".
3. Escolher a mesma ferramenta do armário em duas operações e dar T diferentes: gera.
4. Dar o mesmo T a duas ferramentas diferentes: aparece o erro e não gera.
5. Gerar o G-code: a linha `(FERRAMENTA T1 TOPO D16 CORTE45 F1)`.
