## TORNO-STEP-01: relatório
**Feito:**
- A leitura 3D do torno não perde mais a flange: numa peça com furos fora do eixo (flange Ø100 com 6 furos Ø9 em Ø70) o perfil saía Ø61, porque o corte passava pelo meio dos furos. Agora o corte foge dos ângulos com furo, rasgo ou ressalto e um corte partido em pedaços só vale se não houver um inteiro.
- Raio exato quando o corte cai entre dois vértices da malha: na mesma flange, o cubo saía Ø43,996 e o furo Ø23,988; agora saem Ø44 e Ø24.
- Bruto com Ø menor que a peça trava Gerar e Enviar: "Bruto Ø62 menor que a peça (Ø100)". O aviso aparece na linha do bruto da árvore, no rodapé e nas pendências, com atalho para a Preparação. Salvar não trava.

**Arquivos:**
- `src/CncStudio.Core/Cam/LatheRevolution.cs` (ângulos do corte, corte inteiro, raio exato)
- `src/CncStudio.Core/Cam/LatheJob.cs` (`StockProblem(job)`, `StockTooSmall`)
- `src/CncStudio.App/Modules/LatheJobView.axaml.cs`, `LatheJobView.Tree.cs` (usam a pendência do trabalho)
- `tests/CncStudio.Core.Tests/TornoStep01Tests.cs` (novo)

**Testes:**
- Aprovados: `TornoStep01Tests` (flange com 4, 6 e 8 furos, raio exato, bruto menor), `Torno3D01Tests`, classes do torno (`Lathe*`, `Torno*`, `Desk01*`) e `PecasTeste`. O teste da flange foi visto falhando com Ø61 antes da correção.
- Reprovados: nenhum
- Não executados: a suíte completa do Core, que fica com a Prévia; `CncStudio.Step.Tests` (o projeto STEP não mudou). 2 testes do T1 já estavam marcados como ignorados.
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum

**Limitações e pendências:**
- Conferido com o STEP real da flange por um programa de console com o mesmo código do app: fora Ø44 até Z-16 e Ø100 até Z-26, furo Ø24. Ainda não conferido pela tela do `.exe`.
- Trabalho já salvo guarda o perfil lido antes: para corrigir, abrir o STEP de novo.
- Trabalho antigo com bruto menor que a peça agora não gera até corrigir o Ø do bruto.
- Peça com detalhes em volta toda (sextavado) segue como antes: corte da maioria e aviso.

**Como validar:** `Bolted Flange.step`
1. CAM, Torno, trabalho novo, abrir o STEP.
2. O perfil mostra Ø44 até Z-16, Ø100 até Z-26 e furo Ø24, com o aviso dos furos.
3. Pôr bruto Ø62: Gerar fica travado com "Bruto Ø62 menor que a peça (Ø100)".
4. Pôr bruto Ø105: a pendência some.
