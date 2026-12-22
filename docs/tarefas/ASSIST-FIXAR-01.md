# Ficha ASSIST-FIXAR-01: conferir a morsa no plano
Tamanho: M · Base: origin/dev em 860d393 · Ramo: ajuste-ASSIST-FIXAR-01
Objetivo: antes de aplicar o plano, o Assist diz se a peça cabe na morsa escolhida e se alguma operação corta o mordente.
Pode mexer: `Core/Assist` (morsa e revisão do plano), a tela Revisar do Assist, a ligação com a Fixação do Trabalho, testes novos e `docs/produtos/assist.md`.
Não pode mexer: gerador do CAM, pós, formato do trabalho e da biblioteca, e os 8 G-codes de referência.
Testes autorizados a mudar: nenhum. Se algum precisar mudar, parar e perguntar.

Como fica:
- Quadro Morsa na tela Revisar: morsa da biblioteca, sentido do aperto (X ou Y) e altura de pega. Nada preenchido.
- Confere a abertura, a pega contra a altura do mordente, o comprimento (só aviso) e as operações que descem abaixo do topo do mordente do lado do aperto, com os milímetros.
- O bruto vem do Trabalho fresa. Faltando um dado, diz qual e não mostra resultado.
- Quadro vazio (grampos, vácuo, dispositivo): o plano segue como antes.
- Ao aplicar, a morsa entra na Fixação do Trabalho se ela estiver vazia.
- Só medidas, com a morsa centrada no bruto e os mordentes encostados. Nunca diz "peça segura".

Fatias:
- S1: cálculo no Core, com testes.
- S2: quadro Morsa na tela Revisar. Imagem aprovada antes.
- S3: F1 com o plano do STEP, fixação gravada no Trabalho e relatório.

Pronto quando:
1. F1 com aperto em Y e pega de 10 mm: o contorno entra 10 mm no mordente e pode ir até 30 mm.
2. Com o contorno em 30 mm, ou fora do plano, o aviso some.
3. Morsa 4": avisa que a peça de 124 mm sobra do mordente de 100 mm. Morsa 5": não avisa.
4. Sem bruto ou com campo vazio, diz o que falta.
5. Suíte do Core verde e 8 G-codes iguais.

Decisões já tomadas (Igor, 22/12): quando bate no mordente, avisar e deixar aplicar.

Fora desta ficha: castanhas e torno, grampos e vácuo, morsa no 3D, pontes no contorno e colisão com o suporte.

Como trabalhar: regras do CLAUDE.md. PR em rascunho para o `dev`, sem merge, sem tag e sem workflow à mão.
