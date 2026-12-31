## CAM-FIXACOES-02: relatório
A sobra de uma fixação chega na seguinte com a forma que ficou, no CAM, e o Code vira a peça a cada M00. Sem ficha: o Igor deu a ordem na conversa e aprovou a imagem do Code (`docs/mockups/CODE-M00.png` e `CODE-M00b.png`), em 29/12/2026.

**Base:** o ramo do PR 404 (CAM-FIXACOES-01). Enquanto o 404 não entrar no `dev`, este PR mostra também os commits dele. Mesclar o 404 primeiro.

**Feito no CAM:**
1. **É um bloco só, do começo ao fim.** Bolsões e furos de todas as fixações anteriores acompanham a peça quando ela gira.
2. **3D da fixação aberta:** o bolsão da fixação 1 aparece de lado na 2. Já aparece ao criar a fixação, antes de ter zero ou operação, e ajuda a escolher a posição.
3. **Contas da fixação seguinte:** "começar no material", resto, avisos e peça × bruto usam essa sobra, vista de cima. Um bolsão virado para cima conta com a altura exata. Um bolsão de lado, que a ferramenta não alcança por cima, não muda a conta.
4. **Material tirado e sobra (cm³)** já descontam os bolsões.
5. **Mudou uma operação:** só as fixações seguintes são refeitas, mesmo quando as medidas da sobra continuam iguais.
6. Sobra que é um bloco simples continua só pelas medidas, como no 404.

**Feito no Code (fresa):**
1. **Linha no programa.** O CAM grava, logo depois do `M00`, um comentário como `(FIXACAO 2: GIRO X-90, G55 EM X0 Y-15. Z-25. DO G54)`. A máquina ignora. Vale também para arquivo aberto do disco.
2. **O play para no `M00`** e uma faixa amarela diz como virar a peça. ▶ continua.
3. **A peça vira com o que já foi usinado**, e as batidas em rápido são conferidas contra essa sobra.
4. **Faixa em cima do gráfico** com a fixação, o zero e o giro. **Barra do tempo** com um trecho por fixação e o M00 entre eles. Voltar para antes do M00 desvira a peça.
5. **Percurso, 2D e câmera** acompanham só a fixação mostrada. As cotas do bruto aparecem só na primeira.
6. **Sem a linha, ou com outro G5x depois dela:** aviso no `M00`, faixa vermelha, e o Validar para de dar como conferido dali em diante. O Code não adivinha o giro.
7. `M00` antes do primeiro corte ou depois do último não conta como troca de fixação.

**Tempo medido neste PC, no Code:** programa com 2 fixações, abrir e simular até o fim, 0,15 s; com 4 fixações, cerca de 2 s, já com a geração no CAM.

**Tempo medido neste PC, no CAM:** três fixações com faceamento e dois bolsões, cerca de 1,5 s no total, fora da tela. O desenho da sobra leva cerca de 0,5 s.

**Testes:**
- Novos: `CamFixacoes2Tests` (5 no Core) e um caso em `FixacoesViewTests` (janela real, fotos 1280×720); `CodeFixacoesTests` (16 no Core) e `CodeFixacoesViewTests` (2 na janela real).
- Suíte do Core: 3.888 aprovados, 2 ignorados (já eram), mais os 21 novos. Os 8 G-codes de referência não mudaram. Os 2 que reprovavam foram ajustados (abaixo) e passaram.
- **Testes antigos alterados (2), com autorização do Igor na conversa em 29/12/2026.** Em `CamFixacoesTests`, `Programa_unico_para_com_m00_na_posicao_de_parada_e_chama_tudo_de_novo` e `Siemens_para_com_m0_e_o_zero_da_maquina_sem_corretor` pediam o `G55` colado no `M00`; agora esperam a linha do giro entre os dois.
- A versão Web compila; ela usa o mesmo Core, e a tela dela não mudou.

**Teste no `.exe` (Windows, 29/12/2026):** passou.
- Bloco 80×30×50 com faceamento e bolsão em duas faces: gerado no CAM, salvo e aberto do disco no Code. A linha do giro saiu certa.
- O play a 50× parou no `M00` e continuou no ▶. A peça virou com o bolsão da face 1 de lado, sem batida acusada.
- Voltar na barra desvirou a peça e trouxe as cotas. O 2D mostrou só o percurso da fixação 2.
- Com a linha apagada: aviso, faixa vermelha e "não conferida" na barra.
- O CAM travou o G-code por "cortou além da peça", porque o bloco de teste não tem os bolsões desenhados. Foi liberado só para simular.

**Não conferido:**
- Nada rodou em máquina.
- No `.exe`, só a fresa em Fanuc, com 2 fixações. Siemens e 4 fixações ficaram nos testes automáticos.
- Peça em STEP com acabamento 3D em várias fixações.

**Limitações:**
- No 3D a sobra é feita de cubinhos de cerca de 0,3 mm numa peça de 85 mm. Serve para conferir, não para medir.
- O programa não avisa quando o bolsão de lado deixa a peça sem apoio ou sem encosto no mordente.
- "Enviar ao Code" continua mandando só a fixação aberta. Para ver a peça virar, abrir no Code o programa inteiro.
- No 2D, a partir de um programa com giro, aparece só o contorno do bruto, sem o material tirado.
- Morsa, calços, batente e o próprio giro na mão: não conferidos.
- Só na fresa.

**Diferença da imagem aprovada:** a etiqueta M00 fica em cima da barra do tempo, entre os dois trechos, e não embaixo.

**Achado antigo, não corrigido:** com a tela Dividida em 1280, o botão "Mostrar" fica cortado ou fora da faixa de botões.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
