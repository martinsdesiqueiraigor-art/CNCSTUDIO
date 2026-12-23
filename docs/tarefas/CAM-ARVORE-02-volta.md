## CAM-ARVORE-02: relatório
**Feito:** os dois defeitos que o teste no .exe (build 687, peça F1) achou na árvore da fresa, com a correção liberada pelo Igor em 23/12.
- "Trajetória: não gerada" na operação 8, com a trajetória na tela: o texto era escrito enquanto o bruto por operação ainda calculava e não mudava depois. Agora a linha e a dica acompanham o cálculo.
- "Não dá para gerar" que aparecia por alguns segundos: criar, renomear ou desfazer grupo e trocar uma operação de grupo sem mudar a ordem não recalculam mais nada, porque o programa é o mesmo. Quando a mudança pede cálculo, a barra diz "Calculando o material…" e a operação de resto não aparece como inválida. Gerar e Enviar continuam desligados até o cálculo terminar.

**Arquivos:** `JobView.Tree.cs`, `JobView.axaml.cs`, `JobView.StartStock.cs`, `JobBar.cs`, `CamOpRow.cs`. O Core não mudou.

**Testes:**
- App no Linux com a F1 em 1280×720: grupo novo, trocar a última operação de grupo, renomear e desfazer: nenhum recálculo, programa idêntico e barra em "Pronto para gerar". Desligar uma operação: "Calculando o material…" e, no fim, a operação 8 com "Trajetória: gerada".
- Testes alterados: nenhum. Testes novos: nenhum (só tela).
- Não executados: suíte do Core (o Core não mudou; a Prévia roda).

**Limitações e pendências:** não conferido no .exe do Windows.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` com o banco da F1.
1. Esperar o cálculo e escolher a operação 8: "Trajetória: gerada".
2. Criar um grupo: a barra continua em "Pronto para gerar".
3. Desmarcar a caixa da operação 1: a barra mostra "Calculando o material…" e volta a "Pronto para gerar".
