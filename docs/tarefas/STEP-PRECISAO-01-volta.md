<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoBVakjHy9zBSVqVniMRxTNf)_

## STEP-PRECISAO-01: relatório
O Acabamento 3D de peça STEP passa a respeitar a Tolerância 3D digitada. Ficha: `docs/tarefas/STEP-PRECISAO-01.md` (PR 1), aprovada pelo Igor em 27/12 no cartão ("Aprovar os dois PRs"). Base: `dev` em 25a7538, já com o Desbaste 3D.

**Decidir antes do merge: o tempo passou do limite da ficha em dois casos** (tabela de tempo). A espera é fora da tela.

**Quanto a ferramenta entra na peça do CAD, com tolerância 0,02, medido também entre os pontos:**

| Peça | Antes | Agora | Limite |
|---|---|---|---|
| F1, calota R16,25 (Nível Z) | 0,042 mm | 0,011 mm | 0,02 |
| Peça livre, Varredura em X | 0,069 mm | 0,019 mm | 0,02 |
| Peça livre, Nível Z | 0,061 mm | 0,019 mm | 0,02 |

O programa dessa operação fica mais longo: 48% na F1 e de 14% a 47% na peça livre.

**Tempo a mais, na nuvem:**

| Peça | Leitura fina (uma vez por tolerância) | Percurso | Soma | Limite |
|---|---|---|---|---|
| F1, Nível Z | 0,1 s | 0,4 s | **0,55 s** | 0,5 s |
| Peça livre, Varredura em X | 1,1 s | 0,5 s | 1,6 s | 3 s |
| Peça livre 100 × 100, Nível Z de 1 mm | 1,1 s | 2,9 s | **3,9 s** | 3 s |

Nas mudanças seguintes não há leitura de novo, e os três ficam dentro do limite. Esse percurso antes era calculado na própria tela, que parava; agora ela fica livre. Recomendo aceitar. Para baixar mais, seria preciso mexer no gerador do Nível Z, que está fora desta ficha.

**Feito, por fatia:**
1. **Leitura.** `CamFinePart` guarda a peça lida em metade da tolerância, entre 0,005 e 0,05 mm, no mesmo lugar e com os mesmos giros da malha de sempre. Não vai para o arquivo.
2. **Acabamento e conferência.** Varredura em X e Nível Z usam a malha fina e a outra metade da tolerância. O conferidor compara essa operação com a mesma malha.
3. **Tela.** Leitura e percurso rodam fora da tela. Até terminarem, a árvore mostra "lendo a peça…" e Gerar, Enviar e Copiar esperam. As leituras saem do STEP que foi aberto, mesmo que o arquivo mude no disco.
4. **Avisos (Conferir).** Peça em STL (vale a precisão do arquivo), tolerância abaixo de 0,01 mm, face que a malha fina não tem e STEP que não abriu na precisão pedida. Nos dois últimos o acabamento usa a malha de sempre.

**Conferido:**
- F1 em STEP: as outras operações dão o mesmo percurso. Com o programa inteiro, o conferidor não acusa nada e a comparação peça × bruto não acha invasão, igual a antes. A peça livre também.
- Calota escolhida pela face: achada nas malhas de 0,025, 0,01 e 0,005 mm.
- `F1.nc` e os 8 G-codes de referência iguais.
- Suíte do Core: 3764 aprovados, nenhum reprovado, 2 ignorados.
- `CncStudio.Step.Tests`: 13 aprovados.
- `CncStudio.App.Tests` (fora do CI): o teste novo da espera passa. Os 8 que falham são os mesmos já registrados (6 precisam do Windows e 2 são do `AssistEstrategia01ViewTests`).

**Testes existentes alterados: nenhum.** Novos: `StepPrecisao01Tests` (17), `StepPrecisao01MeshTests` (4) e `StepPrecisao01ViewTests` (1), mais uma peça livre em STEP feita para o teste.

**O que muda para quem usa STL:** nada no G-code, só o aviso novo. A F1 e a F2 de teste usam STL.

**Testar no .exe, quando o PC voltar:**
1. Abrir a F1, trocar a peça por `F1.step` e deixar o Acabamento 3D com tolerância 0,02.
2. Conferir que a árvore mostra "lendo a peça…" por um instante e que o Gerar libera sozinho.
3. Mudar a tolerância para 0,01 e dar OK: a tela não pode travar.
4. Mudar para 0,006: aparece o Conferir de que a malha para em 0,005.
5. Simular e olhar a calota.

**Não deu para conferir:** o `.exe`, o tempo no PC do Igor, um STEP de cliente e a máquina de verdade.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxSoCq8tf7WsUzxzCj
