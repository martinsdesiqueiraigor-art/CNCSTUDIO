## CAM-FIXACOES-01: relatório
Uma morsa, várias fixações: segunda parte do passo 2 do [plano mestre](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/blob/dev/docs/PLANO-MESTRE.md). Sem ficha: o Igor aprovou o desenho (`docs/mockups/FIXACOES.png` e `FIXACOESb.png`) e deu a ordem na conversa, em 29/12/2026. Base: `dev` em b9ea4b4.

**Feito:**
1. **Fixações:** "+ Fixação" cria a seguinte. Cada uma tem posição da peça, bruto, zero, G5x e operações. A nova nasce na posição da anterior, com G5x e zero vazios, e pede para confirmar a posição.
2. **Posição pela face:** clicar numa face no 3D e mandar para o mordente fixo, o apoio ou para cima. ↺ e ↻ rodam 90° sem tirar a face do lugar.
3. **Posição pelo giro:** X, Y e Z de 90 em 90°, e 180° em torno do X ou do Y.
4. **Bruto:** o que sobrou da anterior, como bloco. Mudou uma operação, as fixações seguintes são refeitas.
5. **Programa só:** no fim de cada fixação, Z no limite, mesa na posição de parada, `M00 (FIXACAO 2 - FACE 1 NO MORDENTE FIXO)`. A seguinte chama de novo G5x, ferramenta, rotação, G43 e refrigeração. No Siemens sai `M0`. Também há "Um por fixação".
6. **Perfil da máquina:** posição de parada em X e Y (G53). Em branco, o eixo não se move. Vale no M00 e, se marcada, no fim do programa.
7. **Travas:** posição sem confirmar, dois G5x iguais no mesmo programa, falta em qualquer fixação, giro do 4º eixo junto com várias fixações. Aviso grave de qualquer fixação pede liberação.
8. **Avisos:** contorno na ponta da peça (batente), nenhuma face já usinada no mordente fixo ou no apoio, perfil sem posição de parada.
9. **Arquivo do trabalho:** versão 13 quando há mais de uma fixação. O Casillas anterior (12) recusa o arquivo, em vez de abrir só com a primeira. Com uma fixação só, sai na mesma versão de antes.

**Diferenças para o desenho aprovado:**
- O Z0 continua "Topo" e "Base" da peça pronta. A imagem dizia "Z0 no apoio". Se ainda há sobra embaixo, a base da peça fica acima do apoio.
- "Face n" é a face que fica para cima na fixação n. Antes de existir a fixação dela, o lado aparece como "lado ainda sem usinar".
- O 3D não desenha a morsa: só os rótulos "mordente fixo" e "apoio".
- Só a última fixação pode ser apagada, e só gira fixação sem operações.
- Fixação nova pede a peça em STEP ou STL. O DXF não mostra os outros lados.
- "Enviar ao Code" manda só a fixação aberta.

**Testes:**
- Novos: `CamFixacoesTests` (14 no Core), com o exemplo do desenho: 85×35×55, 85×52,5×35, 80×32,5×52,5 e 80×50×32,5. `FixacoesViewTests` (1 na janela real do Windows, 1280×720, que cobre também o defeito do `.exe`).
- Suíte do Core inteira: 3.890 aprovados, 0 reprovados, 2 ignorados (já eram). Os 8 G-codes de referência não mudaram.
- Testes antigos alterados, com autorização do Igor em 29/12/2026: `CamJobTests`, `CamJobProgramTests`, `CamJobZeroTests` e `CamJobStockShapeTests`. Só a versão futura que precisa ser recusada, de 13 para 14.
- Testes de tela antigos: 3 reprovam, e reprovam igual no `dev` sem esta mudança: `Operacao_nasce_da_geometria_escolhida` (rosca) e os 2 casos de `Escolhe_a_estrategia_e_aplica`. Outros 4 reprovaram com várias partes rodando juntas e passaram depois, em rodadas menores ou sozinhos; 2 deles também reprovaram no `dev` nessa condição.

**Teste no `.exe` (29/12/2026, Windows), passou:**
- Perfil da máquina: campos de parada vistos e gravados (Y = 0).
- Duas fixações: clique do mouse na face, mordente fixo, sobra de 85 × 52,5 × 35, zero, G56 e faceamento criado clicando na peça.
- Programa com `G0 G53 Y0.` e `M00 (FIXACAO 2 - FACE 1 NO MORDENTE FIXO)`; arquivo salvo na versão 13 e reaberto; "Enviar ao Code" abriu só a fixação 2, sem erros.
- **Um defeito achado e corrigido:** com o cartão da fixação aberto, o clique numa face continuava escolhendo a posição mesmo depois de confirmada, e não dava para criar operação. Agora, confirmada a posição, o clique volta a ser o de sempre; "Pela face" reabre a escolha e pede nova confirmação.

**Não conferido:**
- Nada rodou em máquina.
- Peça em STEP com acabamento 3D em várias fixações não foi testada.
- Morsa, calços e batente: não conferidos pelo programa.

**Limitações:**
- Bolsões e furos feitos antes não aparecem na sobra. O programa pode cortar no ar, ou não acusar que falta apoio onde já há bolsão.
- O programa com todas as fixações, aberto no Code, é simulado como se a peça não girasse no M00. Para simular, usar "Enviar ao Code" em cada fixação.
- O Desfazer recomeça ao trocar de fixação.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
