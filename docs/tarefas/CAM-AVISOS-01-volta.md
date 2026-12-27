## CAM-AVISOS-01: relatório
**Feito:**
- Fatia 1: classe `CamWarnings` no Core, com a lista única já classificada (falta, grave, conferir, lembrete, conferido) e a operação em cada mensagem.
- Fatia 2: painel de avisos com graves no alto e lembretes fechados num botão; linhas da operação escolhida realçadas; "Ver no 3D" na sobra.
- Fatia 3: árvore (selo e contagem, sem textos), rodapé e Validar usam a mesma lista. O corte além da peça acusa só a operação que cortou.
- Fatia 4: um item por falta na barra; o clique fecha o Validar e abre o campo; escolher de novo uma ferramenta usa o T que ela já tem.
- O G-code não muda e Gerar trava só pelo que já travava.

**Arquivos:**
- Core: `CamWarnings.cs` e `CamWarnings.Simulated.cs` (novos), `CamJobValidation.cs`, `CamJobValidation.Leftover.cs`, `ToolBankPick.cs`.
- App: `AvisosConsole.List.cs` e `JobView.Warnings.cs` (novos), `AvisosConsole.cs`, `CamTreeDrag.cs`, `JobBar.cs` e as partes de `JobView`.
- Testes: `CamAvisos01Tests.cs` (novo) e os quatro listados abaixo.

**Testes:**
- Aprovados: suíte inteira do Core, 3420 (uma vez, no fim); 2 pulados que já eram pulados no `dev` (T1: rosca sem canal de alívio e rápido no material)
- Reprovados: nenhum
- Não executados: `CncStudio.Step.Tests` (nada de STEP mudou); o .exe do Windows
- Teste mestre (8 G-codes): verde, sem programa de referência alterado
- Testes alterados, todos autorizados na ficha e só em nível, texto ou ordem: `CamJobValidationTests`, `CamSuporte01Tests`, `CamSobra01Tests` e `BancoT01Tests` (T repetido). `FlangeAvisos01Tests` e `CamAnel01Tests` passaram sem mudar.

**Conferido na tela (Linux, 1280×720):**
- F1 com mínimo de sobra 0,5 mm: 5 para conferir e 17 lembretes, nenhum grave.
- F1 com a op. 8 4 mm mais funda: um grave, só na op. 8 (5,8 cm³).
- F1 com a op. 10 sem ferramenta: um item na barra. Com a op. 10 já escolhida e o Validar aberto, o clique fechou o Validar e pôs o foco na escolha do armário.
- F1 com passe em Z de 99 mm no desbaste adaptativo: o item da barra leva ao campo "Passe em Z" (antes o clique não fazia nada).
- F2: 3 para conferir (sobra de 168 mm³ na op. 3, máquina e armário).
- T1: a tela do torno abre com os avisos no formato de antes; nenhum arquivo do torno mudou.

**Limitações e pendências:**
- Parede mais alta que o corte sem material simulado (eixo rotativo ou bruto desligado) entra em Conferir, não em Grave: ali só dá para olhar a profundidade digitada.
- Com eixo rotativo, "sobra conferida só na vista de cima" também entra em Conferir.
- Mensagens de comando (abrir, salvar, ler DXF) aparecem no painel, mas não entram na contagem, porque somem na próxima mudança.
- Os G00 e o porta-ferramenta são conferidos depois do bruto por operação, fora da tela; até terminar, aparece "calculando o material".
- A folha de setup sai com a mesma lista, sem os lembretes.
- Falta conferir no .exe do Windows.

**Como validar:** abrir `tests/pecas-teste/F1/F1.casillas-job` com o armário da F1.
1. Validar, digitar 0,5 em "Avisar sobra acima de": 5 para conferir e 17 lembretes.
2. Op. 8, Alturas, "Z fundo" 4 mm mais fundo: um grave, só na op. 8.
3. Desfazer. Adicionar uma operação sem escolher ferramenta, abrir o Validar e clicar no item da barra: abre a escolha do armário.
4. Nessa operação, escolher F2: o T sugerido é o que o F2 já tem.
5. Escolher operações na árvore: aparece só a contagem, e o clique nela mostra as linhas no painel.
