## CAM-RESTO3D-02: relatório
**Feito:**
- Fatia 1: clique e digitação feitos durante o recálculo não se perdem mais, na fresa e no torno.
- Fatia 2: o Validar que se refaz ao fim do cálculo não apaga mais o que se digita em "Avisar sobra acima de".
- Conferido no .exe do Windows, em 1280×720: Siemens na F2 e na F1, resto da op. 7 da F1 e os três painéis.

**Causa do Passo lateral vazio:** criar a operação trava a tela por cerca de 2 s na F1 e troca o painel. O Windows guarda os cliques feitos nesse tempo, mas o Avalonia procura o alvo no último quadro desenhado, que ainda é o do painel antigo. O clique não acha o campo novo e o valor digitado some. O mesmo acontecia em qualquer campo: preencher, dar Enter e clicar no próximo em menos de 2 s perdia o próximo.

**Correção:** ao fim do recálculo, a tela é desenhada antes de o próximo clique ser lido (`CamFrame`, só no Windows).

| Digitar depois de criar (F1) | Sem a correção | Com a correção |
|---|---|---|
| 0,2 a 1,2 s | Passo e Passe em Z vazios | os dois entram |
| 1,7 a 1,9 s | Passo vazio, Passe em Z entra | não medido |
| 2,5 s ou mais | os dois entram | os dois entram |

A linha do meio é o defeito relatado na CAM-RESTO3D-01. **Ressalva:** naquela vez a digitação veio uns 6 s depois do clique, mais que a trava medida aqui. O mesmo sintoma foi reproduzido, mas não há prova de que aquela vez foi por isso; a janela perder o foco por um instante dá o mesmo efeito.

**Resultado no .exe (Topo Ø3, passo lateral 1, ignorar 0,05):**

| Caso | Sobra antes | Depois | Simulação no Code |
|---|---|---|---|
| F2, calota (op. 3), Siemens, passe em Z 1 | 168 mm³ | 0,7 mm³ | 10812 blocos, 0 erros, 0 avisos |
| F1, calota (op. 10), Siemens, passe em Z 1,5 | 552 mm³ | 7 mm³ | 11776 blocos, 0 erros, 0 avisos |
| F1, resto do desbaste (op. 7), Fanuc, passe em Z 1,5 | 16 mm³ | 8 mm³ | 6510 blocos, 0 erros, 0 avisos |

Nos três: corte além da peça 0 e nenhum G00 no material. Esses dois números e o 0,7 vêm da conta feita sem a tela, com o código do ramo; o .exe mostra "menos de 1 mm³". Na F1, criar e digitar logo em seguida, sem esperar, funcionou no .exe.

**1280×720:** Usinar resto, Propriedades e Validar sem corte nem sobreposição. Com o aviso "Nenhuma fresa limpa", o Usinar resto ganha rolagem, e o botão de criar ainda aparece inteiro.

**Arquivos:**
- App: `CamFrame` (novo), `JobView.axaml.cs`, `JobView.Draft.cs`, `JobView.Leftover.cs`, `LatheJobView.axaml.cs`.
- Testes: `tests/CncStudio.App.Tests` (projeto novo, só Windows, fora da .sln e do CI, como o do STEP).

**Testes:**
- Aprovados: `CncStudio.App.Tests`, 3 de 3. Sem a correção os três falham; no torno, 34 de 40 valores se perdiam.
- Reprovados: nenhum
- Não executados: suíte do Core (o Core não mudou; fica com a Prévia) e o torno no .exe (só no teste automático com janela real).
- Teste mestre (8 G-codes): não rodado, o Core não mudou
- Testes alterados: nenhum

**Limitações e pendências (notas, nada disso foi mexido):**
- A trava de cerca de 2 s no recálculo da F1 continua; só não perde mais o que se digita.
- Em 1280×720, fora dos três painéis: na barra sobre o 3D, "Ver sobra" sai cortado ("Ver sob"); na Linha do tempo, "sem tempo" encosta em "Pronta" enquanto há operação incompleta.
- Na op. 7 da F1, o Validar diz 24 mm³ (até 1 mm) e o painel Usinar resto diz 16 mm³ (até 0,7 mm).
- O título da janela não acompanha o CAM: com a F1 aberta, mostrava ainda o programa da F2.
- O resto da calota da F1 segue com 19 entradas a prumo; o Validar avisa.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` com um armário que tenha a Topo Ø3 (`F2.casillas-ferramentas` tem).
1. Validar, digitar 0,5 em "Avisar sobra acima de" e clicar "Usinar resto" na linha da op. 10.
2. Marcar Topo D3, digitar 0,05 em "Ignorar resto mais fino que" e criar.
3. Sem esperar, clicar em Passo lateral, digitar 1, clicar em Passe em Z, digitar 1,5 e dar Enter. Os dois ficam preenchidos.
4. O Resultado mostra 7 mm³ (antes, 552 mm³).
