## CAM-DESBASTE-VOLTAS-01: relatório
**Depende do PR 385 (CAM-NIVELZ-01):** este ramo parte dele. Até o 385 entrar no `dev`, este PR mostra também os commits dele. Fazer o merge do 385 primeiro.

**Feito:**
- Fatia 1: percurso em voltas (`SurfaceRoughLoops`). As voltas, a rampa e a ligação do "Usinar resto" foram separadas em `LoopGrid` e `LoopPath` e servem aos dois.
- Fatia 2: percurso e ângulo da rampa na operação e no arquivo, com os testes das fatias 1 e 2.
- Fatia 3: lista Percurso e campo Ângulo da rampa.
- Fatia 4: conferência na F2 (só nela, por ordem do Igor em 26/12).

**Resultado na F2, op. 2 (Topo Ø6, rampa 3°, simulado):**

| Passo lateral | Percurso | Tempo de corte | Descidas | Sobra depois do desbaste |
|---|---|---|---|---|
| 3 (o da F2) | Voltas | 43 s | 4 | 3515 mm³ |
| 3 (o da F2) | Linhas em X | 76 s | 58 | 4407 mm³ |
| 5 | Voltas | 57 s | 6 | 3515 mm³ |
| 5 | Linhas em X | 43 s | 34 | 5137 mm³ |

Em todos: corte além da peça 0 e nenhum G00 no material. A sobra inclui os degraus entre os níveis e o que o acabamento tira.

**"Pronto quando":**

| | Critério | Conferido |
|---|---|---|
| 1 | Menos descidas e tempo não maior | sim no passo da F2. Com passo 5, menos descidas, mas 14 s a mais, por causa das voltas extras |
| 2 | Sem corte na peça e sem G00 no material | sim, na simulação do Core |
| 3 | Sobra não maior e sem núcleo em pé | sim: a sobra com passo 5 é a mesma do passo 3 |
| 4 | Lado aberto entra por fora do bruto | sim, em peça simples de teste, com bruto quadrado e redondo. Na F1 não foi conferido |
| 5 | Ângulo vazio trava o Gerar | sim, no Core e na tela |
| 6 | Voltar para linhas; salvar e reabrir | sim: programa idêntico (voltar: Core e tela; reabrir: Core, Fanuc e Siemens) |

**Arquivos:**
- Core: `SurfaceRoughLoops`, `LoopGrid` e `LoopPath` (novos), `SurfaceRoughing`, `SurfaceRest`, `Surface3D`, `Surface3DMemory`, `CamJobInfo`, `CamJobJson`. `CamWarnings` não precisou mudar.
- App: `JobView.Props`.
- Testes: `CamDesbasteVoltas01Tests` (novo, 13).

**"Usinar resto":** dois percursos na F2 (Topo Ø3 e Topo Ø6) saíram idênticos, movimento a movimento, antes e depois da separação.

**Testes:**
- Aprovados: suíte inteira do Core no código final: 3573, com 2 ignorados que já eram (peça T1). Reprovados: nenhum.
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum. Programas de referência alterados: nenhum.

**Limitações e pendências:**
- Não testado: .exe do Windows e máquina real. Na tela, só sem janela, a 1280×720.
- Não olha o que as operações de cima já cortaram: parte do bruto inteiro, como as linhas.
- Passo perto do Ø da fresa pede voltas extras e pode demorar mais que as linhas.
- Com um lado aberto, a volta fecha andando por fora do bruto em avanço de corte.

**Como validar:** abrir `tests/pecas-teste/F2/F2.casillas-job`.
1. Op. 2, aba Estratégia, Percurso: Voltas no contorno e OK. O Gerar trava: falta o Ângulo da rampa.
2. Digitar 3 e OK. A op. 2 passa de 1m 22s para 44 s.
3. Voltar para Linhas em X: o programa é o de antes.
