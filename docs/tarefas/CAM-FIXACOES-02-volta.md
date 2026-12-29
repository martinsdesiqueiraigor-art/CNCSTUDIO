## CAM-FIXACOES-02: relatório
A sobra de uma fixação chega na seguinte com a forma que ficou. Parte do CAM; o Code vem depois da imagem aprovada. Sem ficha: o Igor deu a ordem na conversa, em 29/12/2026.

**Base:** o ramo do PR 404 (CAM-FIXACOES-01). Enquanto o 404 não entrar no `dev`, este PR mostra também os commits dele. Mesclar o 404 primeiro.

**Feito:**
1. **É um bloco só, do começo ao fim.** Bolsões e furos de todas as fixações anteriores acompanham a peça quando ela gira.
2. **3D da fixação aberta:** o bolsão da fixação 1 aparece de lado na 2. Já aparece ao criar a fixação, antes de ter zero ou operação, e ajuda a escolher a posição.
3. **Contas da fixação seguinte:** "começar no material", resto, avisos e peça × bruto usam essa sobra, vista de cima. Um bolsão virado para cima conta com a altura exata. Um bolsão de lado, que a ferramenta não alcança por cima, não muda a conta.
4. **Material tirado e sobra (cm³)** já descontam os bolsões.
5. **Mudou uma operação:** só as fixações seguintes são refeitas, mesmo quando as medidas da sobra continuam iguais.
6. Sobra que é um bloco simples continua só pelas medidas, como no 404.

**Tempo medido neste PC:** três fixações com faceamento e dois bolsões, cerca de 1,5 s no total, fora da tela. O desenho da sobra leva cerca de 0,5 s.

**Testes:**
- Novos: `CamFixacoes2Tests` (5 no Core) e um caso em `FixacoesViewTests` (janela real, fotos 1280×720).
- Suíte do Core: 3.890 aprovados, 0 reprovados, 2 ignorados (já eram), mais os 5 novos. Os 8 G-codes de referência não mudaram.
- Nenhum teste antigo foi alterado.

**Não conferido:**
- Nada rodou em máquina.
- Esta parte não foi testada no `.exe`: só na janela real do teste.
- Peça em STEP com acabamento 3D em várias fixações.

**Limitações:**
- No 3D a sobra é feita de cubinhos de cerca de 0,3 mm numa peça de 85 mm. Serve para conferir, não para medir.
- O programa não avisa quando o bolsão de lado deixa a peça sem apoio ou sem encosto no mordente.
- No Code a peça ainda não gira no `M00`. "Enviar ao Code" continua mandando só a fixação aberta.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
