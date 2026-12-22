# TORNO-BANCO-01: ferramentas completas para o Code

Aprovada pelo Igor em 22/12, com o plano por fatia e os testes a mudar.

## Objetivo
O CAM só gera um programa que o Code consegue simular: ferramenta do banco, com tudo o que o Code pede.

- Torno: toda operação usa ferramenta do banco, como já vale na fresa.
- Comprimento de corte de broca: 10, 15 ou 20 vezes o diâmetro. Broca de centro: 2 vezes.

Tamanho: G (muda o programa gerado e o formato do trabalho). Base: dev. Ramo: ajuste-TORNO-BANCO-01.

## Plano por fatia
1. Dados do torno: a operação guarda o F e o comprimento de corte vindos do banco; o programa grava os dois na linha FERRAMENTA; o Code lê e não os perde no Setup. O torno passa a ter F no banco e T por peça.
2. Regra para gerar: o CAM para e diz o que falta. Broca: Ø, ângulo e comprimento de corte. Bedame: largura. Fresa: Ø e comprimento de corte, mais ângulo na broca e raio na toroidal. No torno, ferramenta fora do banco também para.
3. Code: broca de centro é lida como broca; chanfrador, alargador e mandrilhadora chegam com Ø e comprimento de corte.
4. Telas: botões 2×D, 10×D, 15×D e 20×D; no CAM do torno, escolha pelo F e T editável (imagem aprovada antes).
5. Peça T1 (T5 12 mm, T6 120 mm), testes, fotos e relatório.

## Testes que podiam mudar
Arquivos da peça T1 e os testes que os leem. Os 8 G-codes de referência não mudam.
(Durante a missão o Igor autorizou mais testes; ver a Volta.)
