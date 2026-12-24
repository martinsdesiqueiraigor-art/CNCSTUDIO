## CAM-RESTO3D-01: relatório
**Feito:**
- Fatia 1: previsão da sobra por ferramenta e percurso só no resto 3D (topo, toroidal e esférica), Fanuc e Siemens.
- Fatia 2: operação de resto no trabalho: ordem, recálculo, sobra, salvar e abrir. Grupo "Resto da op. N".
- Fatia 3: botão "Usinar resto" no Validar e no menu da operação 3D (botão direito na árvore), painel com a previsão por fresa. A mensagem de operação criada não aparece mais como "Erro".
- Fatia 4, em parte: tela conferida sem janela com a F1 e a F2. **O teste no .exe do Windows não foi feito** (falta a aprovação na tela do PC).

**Resultado (passo lateral 1; passe em Z 1 na F2 e 1,5 na F1):**

| Peça | Sobra antes | Depois da Topo Ø3 |
|---|---|---|
| F2, calota | 168 mm³ | 0,7 mm³ |
| F1, calota (op. 10) | 552 mm³ | 7 mm³ |
| F1, resto do desbaste (op. 7) | 16 mm³ | 8 mm³ |

Nos três: corte além da peça 0 e nenhum G00 no material.

**"Pronto quando":**

| | Critério | Teste do Core | Tela sem janela | .exe do Windows |
|---|---|---|---|---|
| 1 | Painel da F2 com sobra e previsão por fresa | sim | sim | não |
| 2 | Topo Ø3 cria a operação no grupo, com campos vazios pendentes | sim | sim | não |
| 3 | Preenchida: sobra < 2 mm³, sem corte além da peça e sem G00 no material | sim | só a sobra | não |
| 4 | Duas fresas, duas operações; a segunda corta só o que a primeira deixou | sim | só a criação | não |
| 5 | Mudar o acabamento da calota recalcula o resto | sim | não | não |
| 6 | Salvar e reabrir gera o mesmo programa | sim | sim | não |

**Arquivos:**
- Core: `SurfaceRest` (novo), `Surface3D`, `CamStockTimeline`, `CamLeftover`, `CamJob`, `CamJobInfo`, `CamJobJson`, `CamWarnings`. `RestStock`, `CamPalette` e `CamJobValidation` não precisaram mudar.
- App: `JobView.Resto` (novo) e partes do `JobView`; `AvisosConsole`.
- Testes: `CamResto3D01Tests` (novo) e `F2.casillas-ferramentas` (novo, com a Topo Ø3 "a conferir").

**Testes:**
- Aprovados: suíte inteira do Core no código final: 3481, com 2 ignorados que já eram (peça T1). Inclui 10 testes novos.
- Reprovados: nenhum
- Não executados: teste no .exe do Windows; o menu do botão direito não foi clicado; o 3D não aparece no teste sem janela.
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum. Programas de referência alterados: nenhum.

**Achado e corrigido na conferência da tela:** na F1, o resto do desbaste entrava antes do acabamento da calota e cortava o que era dele. Agora vem depois da última operação que corta na área. A fresa em V do chanfro também impedia o resto 3D; a forma dela é conhecida e passou a valer (só no resto 3D).

**Limitações e pendências:**
- Voltas curtas demais para rampa entram a prumo: 19 pontos no resto da calota da F1. O Validar avisa para conferir se a fresa corta no centro. As rampas curtas chegam a 24°.
- A previsão conta também a camada mais fina que uma célula, que o Validar não acusa. Por isso o painel pode mostrar um pouco mais de sobra que o Validar.
- O resto 3D depende do bruto por operação ligado; não vale com face girada nem bruto em voxel, e o painel diz por quê.

**Como validar:** abrir `tests/pecas-teste/F2/F2.casillas-job` com o armário `F2.casillas-ferramentas` ativo.
1. Validar, digitar 0,5 em "Avisar sobra acima de" e clicar "Usinar resto" na linha da op. 3. Aparece 168 mm³, com Topo D3 em "menos de 1 mm³".
2. Marcar Topo D3, digitar 0,05 em "Ignorar resto mais fino que" e criar. Surge a op. 5 no grupo "Resto da op. 3", com passo lateral e passe em Z vazios.
3. Digitar 1 e 1. O Resultado mostra menos de 1 mm³ (antes, 168 mm³).
4. Salvar, reabrir e gerar: o programa é o mesmo.
