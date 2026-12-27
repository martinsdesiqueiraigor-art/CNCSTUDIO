## CAM-NIVELZ-01: relatório
**Feito:**
- Fatia 1: percurso em nível Z (`SurfaceZLevels`), em Fanuc e Siemens.
- Fatia 2: estratégia e passos na operação, no arquivo e nos avisos.
- Fatia 3: lista Estratégia, Passo em Z, Passo lateral máximo e a linha com o número de voltas.
- Fatia 4: conferência na F2 (só nela, por ordem do Igor em 26/12).

**Resultado na F2 (esférica Ø6, tolerância 0,01, simulado):**

| Onde | Estratégia | Tempo de corte | Descidas | Sobra em cima da face |
|---|---|---|---|---|
| Calota | Nível Z 0,5 e 0,5 | 68 s | 1 | 8,7 mm³ |
| Calota | Varredura em X 0,5 | 164 s | 69 | 12,7 mm³ |
| Chanfro de fora | Nível Z 0,5 e 0,5 | 48 s | 10 | não medida |
| Chanfro de fora | Varredura em X 0,5 | 165 s | 338 | não medida |

Em todos: corte além da peça 0 e nenhum G00 no material.

**"Pronto quando":**

| | Critério | Conferido |
|---|---|---|
| 1 | Uma descida e até 70 s | sim: 1 e 68 s |
| 2 | Sem corte na peça e sem G00 no material | sim, na simulação do Core |
| 3 | Sobra até 10 mm³, topo até 0,05 mm | sim: 8,7 mm³ e 0,009 mm |
| 4 | Passo vazio trava o Gerar | sim, no Core e na tela |
| 5 | Voltar para Varredura em X | sim, no Core e na tela: programa idêntico |
| 6 | Salvar e reabrir | sim, no Core, em Fanuc e Siemens |
| 7 | Chanfro de fora | sim, sem entrar na peça |

**Arquivos:**
- Core: `SurfaceZLevels` (novo), `SurfaceFinish`, `Surface3D`, `CamJobInfo`, `CamJobJson`, `CamWarnings`. `Surface3DMemory` não precisou mudar.
- App: `JobView.Props`. Uma linha em `JobView.Stock` e outra em `JobView.Draft`, fora da lista da ficha: atualizam o número de voltas na tela.
- Testes: `CamNivelZ01Tests` (novo, 17).

**Testes:**
- Aprovados: suíte inteira do Core no código final: 3560, com 2 ignorados que já eram (peça T1). Reprovados: nenhum.
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum. Programas de referência alterados: nenhum.

**Achado na conferência da F2 e corrigido:** com a tolerância fina da F2 (0,002) as voltas saíam partidas em 354 pedaços. Agora são 39 voltas e uma descida, com teste próprio.

**Limitações e pendências:**
- Não testado: .exe do Windows e máquina real. Na tela, só sem janela, a 1280×720.
- No chanfro, os cantos arredondados saem em pedaços: por isso 10 descidas.
- Escolher também uma face plana grande deixa o cálculo lento (cerca de 10 s neste ambiente, contra 2 s da calota). A área plana não é cortada e a operação avisa.
- A distância é conferida só com a esfera da fresa, como na varredura; o suporte segue a verificação que já existia.

**Como validar:** abrir `tests/pecas-teste/F2/F2.casillas-job`.
1. Op. 3, aba Estratégia, "Onde cortar": escolher a face da calota.
2. Estratégia: Nível Z. Os dois passos aparecem vazios e o Gerar trava depois do OK.
3. Digitar 0,5 e 0,5 e OK. A linha embaixo mostra as voltas e "1 descida".
4. Voltar para Varredura em X: o programa é o de antes.
