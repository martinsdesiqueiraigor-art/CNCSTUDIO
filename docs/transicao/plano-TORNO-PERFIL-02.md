# Plano TORNO-PERFIL-02 (versão enxuta do de 02/12; não foi aprovado)
> Histórico: a tarefa foi feita no PR 266 (10/12). Valem `docs/tarefas/TORNO-PERFIL-02.md` e a Volta dela.


## O que a leitura do código mostrou (em `c753ddb`; reconferir)
1. O tubo já existe no Code (`HandoffStock.CommentText`, pacote). Faltam `LatheStockNote`, `LatheStockInProgram`, `LatheStockRegex`.
2. Desfazer só guarda operações (`Snap()`); basta para a Sequência.
3. O centro da aba Operações não tem abas: "Perfil | Sequência" é novo.
4. `LathePaletteMissingTests` fixa os grupos de `CamPalette.LatheGroups`: montar o grupo Conferir em `LatheJobView`.
5. `build.Operations` vem deslocado pelo Z0 e sem desligadas; o Validar usa `build.Items[i].Result.Operation`.
6. Pendências e atalhos são 1 para 1: Ø interno entra em `StockProblem`.
7. G71 e rosca não têm `Moves`: usar `Cycle.Profile` e `Thread.EndZ − Overrun`.

## Divergências com a ficha
"Op. 8" é a op. 10 (SANGRAR); motivo usa o texto do app ("Falta Avanço do acabamento"); castanha sem comprimento preso vai até o fim do bruto; grupo Conferir na tela.

## Fatias
- **F1 (Core):** `LatheJobStock.Tube` e `InnerDiameter` (`init`); `LatheFixation.ChuckFrontZ` e `MinClearance`; chaves `tube`, `innerDiameter`, `chuckFrontZ`, `minClearance` só quando há; versão não sobe; `LatheJob.cs`, `LatheJobJson.cs`, `CamHandoff.cs`, `CamHandoffProgram.cs`.
- **F2 (Core):** novos `LatheJobValidation.cs` (`Check(job, build, maxRpm, bank)`), `LatheJobSequence.cs` (`Rows`, `WithSpeed`, `WithFeed`, `Summary`), `LatheSetupDims.cs`; `LatheJob.TryMoveOperation` (tira a regra do `MoveSelected`).
- **F3 (App):** cartões Bruto e Fixação; `LatheProfileView.SetSetup` substitui o `LatheSetupSketch` (migrar Ø preso, balanço, contraponto, luneta, Z0); painel Validar.
- **F4 (App):** `LatheSequenceView`, arrastar, rodapé, motivo na dica da árvore.
- **F5:** `T1Part.cs` com a fixação, `T1_REGRAVAR=1`, roteiro parte H, Volta, PR rascunho.

## Riscos a testar
1. Bedame/canal: lado de trás. 2. Z0 na face oposta dá a mesma folga. 3. Voltar a Maciço com Ø interno guardado não grava nem trava. 4. Operação desligada mantém os índices. 5. Mover depois do sangramento ou valor inválido: recusa. 6. Trabalho sem perfil não quebra.
