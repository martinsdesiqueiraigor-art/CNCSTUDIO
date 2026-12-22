# TORNO-VINCULOS-01: aba Vínculos no torno

Ficha e plano aprovados pelo Igor em 22/12. Tamanho M. Ramo: `ajuste-TORNO-VINCULOS-01`.

**Objetivo:** dizer na operação como a ferramenta chega e sai, e quanto o corte passa das pontas do perfil.

- **Aproximação** e **Saída** (torneamento, faceamento, furação e rosca): X e Z juntos (como sempre saiu), Z depois X, ou X depois Z. No canal, no canal de face e no sangramento o caminho é fixo.
- **Prolongar a entrada / a saída do perfil** (torneamento): mm, em linha com o primeiro e o último trecho; vazio = sem.
- **Entrada e saída da rosca:** os campos que já existiam no arquivo aparecem na tela; vazio = 2 passos e 1 passo.
- Sem mexer nos campos, o programa não muda.

**Fora:** G28/G53, contraponto, fresa, Code e web.
**Fatias:** 1. ordem do rápido. 2. prolongamento. 3. aba na tela.
**Testes:** só novos; `T1.nc` e os 8 G-codes não mudam.
