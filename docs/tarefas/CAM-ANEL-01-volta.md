## CAM-ANEL-01: relatório

**Feito:**
- Fatia 1: quando o raio do canto acaba, o anel seguinte fica com canto vivo e continua até o centro, no passo digitado. O caminho novo só entra quando o de antes deixaria sobra. A espiral também: nesse caso ela dá uma volta no anel do centro e segue o anel de dentro pelo ponto mais perto.
- Fatia 2: bolsão que se divide é limpo parte por parte. A fresa sobe, anda por cima e desce onde o fundo já foi cortado no mesmo nível. Nas estratégias de dentro para fora e Espiral, o bolsão dividido fica como antes e avisa.
- Fatia 3: aviso com a operação, a posição (no zero do programa) e o tamanho da maior sobra, em Avisos e no Validar. Não trava o Gerar.

**Resultado na simulação:**

| Peça | Antes | Agora |
|---|---|---|
| F2, material tirado pelo bolsão aberto | 2.890 mm³ | 3.490 mm³ (os 400 mm³ da peça e mais 200 na sobra do bruto, fora da borda) |
| 100 × 60, cantos R10, Ø6 | bloco de 75 × 35 mm no meio | 0 |

F1 e F2: sem corte além da peça e sem G00 no material. A F1 inteira passa de 12:52,6 para 12:53,2 (estimado).

**Arquivos regravados:** `F1.nc` e `F1-unico.nc`, só na operação BOLSAO ABERTO. O exemplo da F1 no Code é o mesmo arquivo. `F1-lateral.nc`, a T1 e os 8 G-codes de referência não mudaram.

**Testes:**
- Suíte do Core: 3.387 aprovados, 2 ignorados, com o teste mestre.
- Código de teste existente alterado: nenhum. Novo: `CamAnel01Tests`.
- Sorteio de 400 bolsões irregulares, fora da suíte: nenhum encostou a fresa na parede. Em 71 ainda ficou alguma sobra, com aviso.
- App: compilado e aberto no Linux a 1280 × 720 com a F1. O 3D depois da operação 6 e a linha no Validar foram conferidos por foto.

**Limitações e pendências:**
- Não testado no .exe do Windows nem em máquina. `CncStudio.Step.Tests` não rodou (nada mudou em `src/CncStudio.Step`).
- Com 60% de passo ainda pode ficar sobra em ponta muito aguda ou em trecho que estreita. O aviso aponta; passo menor costuma resolver.
- O aviso confere o fundo. Resto em canto vivo da parede fica para a etapa 2 do plano.
- Bolsão grande com centenas de facetas demora mais para calcular: 0,7 s com 200 facetas e 2,6 s com 800, num contorno de 280 mm.

**Como validar:**
1. CAM › Fresa: abrir a F1 com o banco da F1, escolher a operação 6 e ver "Depois da operação": sem ilha no bolsão aberto.
2. Abrir a F2 e simular: o bolsão aberto fica limpo.
3. Na operação 6 da F1, pôr o passo em 100% e abrir o Validar: aparece "Op. 6: o bolsão em anéis deixa material no fundo…".
