## CAM-DEFEITOS-693: relatório
**Feito:** os dois defeitos que o teste no .exe achou no build 693, com a correção liberada pelo Igor em 23/12.
- **Janela que trava** (trabalho alterado, Abrir, "Salvar", gravar, abrir outro arquivo): a resposta da pergunta chegava com a janela da pergunta ainda aberta por dentro e a principal desativada, e o seletor de arquivo abria nesse instante. Agora a resposta só vale depois que a pergunta fechou de vez (`ConfirmDialog.AskAsync`). Vale para todas as perguntas desse tipo: Novo e Abrir na fresa e no torno, fechar aba e sair no Code, importar configuração.
- Além disso, depois dos seletores Abrir e Salvar do CAM e do Code, o app confere se a janela principal ficou ativa. Se não ficou, ativa de novo e anota no registro (`WindowGuard`).
- **Propriedades da operação errada** (torno): clicar na caixa de marcar passava a árvore para a operação, mas não refazia o painel. Agora o painel acompanha.

**Arquivos:** `ConfirmDialog.axaml.cs`, `WindowGuard.cs` (novo), `CamView.axaml.cs`, `JobView.axaml.cs`, `LatheJobView.axaml.cs`, `MainWindow.axaml.cs`, `MainWindow.ConfigFile.cs`. O Core não mudou.

**Testes** (App no Linux, antes e depois da correção):
- Ao abrir o seletor, antes havia 1 pergunta ainda presa à janela principal; agora nenhuma. Conferido em Abrir + "Salvar" e Novo + "Salvar", na fresa e no torno, e em Abrir + "Não salvar" no torno. O seletor foi simulado.
- T1, operação 7 escolhida e clique na caixa da 5: antes Propriedades ficava na 7; agora mostra a 5 ROSCA. Desligar e ligar deixa o programa igual ao `T1.nc`.
- Testes alterados: nenhum. Testes novos: nenhum (só tela).
- Não executados: suíte do Core (o Core não mudou; a Prévia roda).

**Limitações e pendências:** a trava só aparece no Windows e **não foi reproduzida aqui**. A causa acima é a provável: foi medida no Linux a pergunta presa, não a trava. Falta repetir a sequência no .exe.

**Como validar no .exe:**
1. CAM fresa: criar um grupo, Abrir, "Salvar", gravar, abrir outro arquivo. A janela tem de responder. Repetir no torno, com "Não salvar" e em Novo + "Salvar".
2. Depois, olhar o registro do dia em `%LOCALAPPDATA%\CncStudio\registros`: a linha "janela principal estava desativada" diz que foi a conferência que salvou, e não a correção da pergunta.
3. T1: escolher a operação 7 e clicar na caixa da 5. Propriedades mostra a 5.
