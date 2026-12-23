## CAM-ROSCA-ROTACAO-01: relatório
**Feito:** a rosca do torno mostrava dois campos de rotação e só um valia (achado do teste no .exe, build 695; correção liberada pelo Igor em 23/12).
- A rosca sai sempre em G97 com a "Rotação (fixa)". "Rotação fixa (0 = G96)", "Velocidade de corte (G96)" e "Rotação máxima" nunca entraram no programa dela: agora não aparecem na rosca e não contam como campo vazio. Trabalho salvo antes abre normalmente.
- No Torno rápido, a rosca também esconde os campos da ferramenta que não valem para ela.
- O aviso de rotação acima do fuso, a linha da ferramenta na árvore e o pacote para o Code usavam a rotação errada na rosca. Agora usam a da rosca.
- Operação nova criada a partir de uma rosca sem velocidade de corte pede a velocidade e a rotação máxima, para não sair G96 S0 nem G50 S0.

**Arquivos:** `LatheJob.cs`, `LatheJobJson.cs` (Core); `LatheJobView.Props.cs`, `LatheCamView.axaml.cs` (App); `LatheThreadSpeedTests.cs` (novo).

**Testes:**
- Suíte do Core inteira uma vez: 3367 passaram, 2 pulados (já eram), 1 falhou, um dos novos. Corrigido em uma linha (a ferramenta passada ao gerador da rosca); depois, só torno, T1 e os 8 G-codes de referência: 680 passaram.
- App no Linux com a T1: programa igual ao `T1.nc`; a rosca mostra só "Rotação (fixa)"; com 700 no trabalho sai `G97 S700`.
- Testes novos: 5. Teste alterado: 1, `LatheT1PrepTests.Operacao_nova_nasce_vazia_e_incompleta`, que exigia "Rotação máxima" em toda operação nova e agora não exige na rosca (autorizado pelo Igor em 23/12, "Pode tudo").
- Depois de tirar "Rotação máxima", com o `dev` atualizado (PR 366): suíte do Core inteira de novo: 3368 passaram, 2 pulados (já eram), com os 8 G-codes de referência.

**Limitações e pendências:**
- Torno rápido: compilado, não aberto na tela. Não conferido no .exe do Windows.

**Como validar:** abrir a T1 e escolher a operação 5 (ROSCA): só há uma "Rotação (fixa)". Mudar para 700: o programa sai com `G97 S700`.
