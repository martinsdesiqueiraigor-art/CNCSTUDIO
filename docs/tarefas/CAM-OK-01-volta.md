## CAM-OK-01: relatório
**Feito:**
- Fatia 1: as Propriedades da operação só aplicam no OK ou no Enter, com o campo mudado em amarelo e o valor de antes ao lado. Cancelar devolve tudo.
- Fatia 2: com mudança à espera, Gerar, Enviar, Copiar, Salvar programa e Desfazer ficam bloqueados com o motivo, e sair pergunta Aplicar, Descartar ou Continuar editando.
- Fatia 3: "Valores iniciais" na árvore, com 10 campos vazios. A operação nova nasce com eles, ou vazia. Os números fixos (50, 2, 0, −5, 2,5, raios 3 e 2, 60%) não aparecem mais.
- Fatia 4: conferência e este relatório.
- O cálculo de trajetória não mudou.

**Arquivos:**
- Core: `CamOperationDraft.cs` e `CamNewOpValues.cs` (novos), `CamJob.cs`, `CamJobJson.cs`, `CamJobInfo.cs`.
- App: `JobView.Draft.cs` e `JobView.NewOps.cs` (novos), as partes de `JobView`, `JobBar.cs`, `CamOpRow.cs`, `CamView.axaml.cs`, `AppSettings.cs`, `MainWindow`.
- Testes: `CamOk01Tests.cs` (novo).

**Testes:**
- Aprovados: suíte inteira do Core, 3444 (uma vez, no fim); 2 pulados que já eram pulados no `dev`
- Reprovados: nenhum
- Não executados: `CncStudio.Step.Tests` (o STEP não foi mexido) e o .exe do Windows
- Teste mestre (8 G-codes): verde, sem programa de referência alterado
- Testes existentes alterados: nenhum

**Conferido na tela (Linux, 1280×720, F1 com o armário dela, mouse e teclado de verdade):**
- Op. 10: dois campos mudados não recalculam; Gerar bloqueia; OK calcula; um Desfazer volta os dois, e o trabalho fica idêntico ao de antes.
- Pergunta ao trocar de operação, trocar de aba, abrir o Validar e fechar a janela. Aplicar, Descartar e Continuar editando fazem o que dizem.
- Desligar a op. 13 na árvore com mudança à espera na op. 10: vale na hora e a mudança continua à espera.
- Op. 7: limite Ø40 e Cancelar: volta "Peça inteira", sem contorno sobrando (neste item a aresta foi escolhida pelo roteiro, não pelo mouse).
- Trocar a ferramenta do armário e cancelar: o trabalho fica idêntico.
- Valores iniciais: número inválido não é aplicado e diz o motivo; contorno novo nasce com Z seguro 30, aproximação 3, topo 0 e passe 1,5, com Z fundo vazio; trabalho novo começa com a cópia do PC; salvar e abrir mantém.

**Limitações e pendências:**
- O campo "Passe em Z" deixou de aparecer na furação: ela desce pelo ciclo e não usa esse número.
- Desmarcar "Usar também em trabalhos novos" e dar OK apaga a cópia do PC.
- Mudar os valores iniciais não entra no Desfazer, que continua só com as operações.
- Os trabalhos que já existem abrem com os números que tinham.
- Não conferido na tela: as perguntas ao salvar e ao abrir com mudança à espera (usam a mesma pergunta das outras saídas).
- Falta conferir no .exe do Windows.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` com o armário da F1.
1. Op. 10, Alturas: mudar Z seguro para 15 e Z de aproximação para 3. Os dois ficam amarelos, Gerar bloqueia e nada recalcula.
2. Clicar na op. 11: aparece a pergunta. Escolher Continuar editando e depois OK: calcula uma vez. Desfazer volta os dois.
3. Op. 7, Estratégia: Escolher na peça, clicar na aresta Ø40 e Cancelar: volta "Peça inteira", sem contorno novo na árvore.
4. Árvore, Valores iniciais: digitar Z seguro 30 e Passe em Z 1,5, marcar "Usar também em trabalhos novos" e OK.
5. Criar um contorno do desenho: nasce com esses valores, e o que ficou vazio aparece pendente. Salvar, abrir de novo e conferir.
