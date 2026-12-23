<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyo3iWEFPFRURBbJTgb4B4jTo)_

# SIM-TORNO-01: três correções da simulação do torno

Defeitos achados pelo Igor no teste do build 536. Pedido dele em 23/12, sem ficha: "Poderíamos fazer várias correções?" e "Pode".

## O que mudou
- **S1, faceamento até o centro.** O movimento que tocava X0 cortava só com a ponta, e o sobremetal da face ficava. Agora a pastilha inteira varre o trecho, também em X-1.6. O que fica solto na frente (até 5 mm ou o alcance da pastilha) cai; o corte de separação não muda. O primeiro rápido, que sai do X0 Z0 suposto, deixou de abrir um furo falso na face.
- **S2, face do bruto.** `(BRUTO D50 X 90 EM Z1)` põe a face em Z1 no Validar do CAM e na simulação do Code. Sem `EM Z`, continua em Z0. "Outro bruto" continua mandando.
- **S3, ferramentas do programa.** O cabeçalho, com as brocas, vale por cima do banco (.exe) e das "minhas ferramentas" (web). O Setup salvo para o programa continua mandando.
- **S4, aviso e botão.** Se o Setup salvo tiver ferramenta diferente da do programa, aparece um aviso com o botão "Usar ferramentas do programa", no .exe e na web. Ele troca só essas ferramentas; bruto e fixação não mudam. Imagem aprovada pelo Igor em 23/12.

## Conferido
- T1 com a face em Z1: antes, alarme nas linhas 25 e 27; agora, nenhum.
- `T1-assist.nc` com o banco da T1: antes, suporte encostando a partir da linha 83; agora, nenhum alarme.
- Exemplos de torno do repositório: volume final e avisos iguais aos de antes.
- Aviso e botão por fotos no .exe (sem tela, no Linux) e na web, PC e celular: o clique troca as ferramentas e o aviso some.
- 23 testes novos em `SimTorno01Tests`. Os 8 G-codes de referência não mudaram.

## Testes alterados (autorizados pelo Igor em 23/12)
Esperavam a face em Z0. Com o ajuste, a suíte do Core passou inteira (3.293, 2 pulados).
- `SetupReviewTests.T1DoProgramaNaPlacaDoCamPassaNaConferencia`: a barra vai 1 mm para a frente; usa 13 mm presos (castanha em Z-76, como no trabalho da T1).
- `TornoResto01Tests.Programa_com_resto_gera_e_a_pastilha_nao_corta_alem_da_ponta`: o trabalho não faceia; usa a barra já faceada (Z0).

## Não conferido
- O .exe no Windows e o 3D (conferido pelo cálculo da simulação e por fotos do 2D).
- A simulação usa a ponta teórica: o umbigo que o raio da pastilha deixa ao facear só até X0 não aparece.

## Fora do escopo
- A folha de setup e as estatísticas do .exe ainda pegam o nome da ferramenta de torno no banco pelo número T.
- Os outros defeitos do teste do build 536 ficam para a segunda rodada.
