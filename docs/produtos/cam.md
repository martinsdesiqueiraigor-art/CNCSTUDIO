# CAM

**O que é:** do desenho ou modelo 3D ao programa Fanuc ou Siemens, para fresa e torno.
**Onde roda:** o CAM completo só no desktop. Na web existe apenas o CAM rápido (ver abaixo).
**Atualizado em** 31/12/2026, até o PR 416.
**Nada do CAM rodou em máquina real:** simule e rode a primeira vez no ar.

## Pronto: fresa
- **Entrada:** DXF, STEP e STL. As faces e arestas do STEP viram operações.
- **Regiões a usinar (STEP ou STL):** na árvore, em Peça, cada degrau, bolsão, rebaixo, janela e furo aparece com o mesmo nome do Assist e por onde abre. Clicar na linha ou na peça escolhe a região inteira; outro clique no mesmo lugar da peça escolhe só a face, com o menu de operações. Renomear, no painel, vale nas duas telas.
- **Cores das regiões (CAM-ASSIST-01):** laranja, escolhida nesta fixação; verde, já usinada, pela leitura do Assist; amarelo, abre por outro lado e pede outra fixação; cinza, disponível. Sem certeza, a árvore diz "confira" e a região não fica verde. Cada fixação lembra as suas regiões enquanto o trabalho está aberto; a escolha não vai para o arquivo.
- **Operações 2D:** Faceamento, Contorno, Bolsão com ilhas, Desbaste adaptativo, Desbaste de resto, Chanfro, Furação e Furação reconhecida no STEP.
- **Volta na parede do adaptativo:** sai também quando o canto do bolsão tem o raio da fresa. Se a fresa não entra em algum canto, a operação avisa que sobra material na parede.
- **Desbaste 3D:** por níveis, em linhas ou em voltas no contorno, com a descida máxima por camada digitada e entrada em rampa, hélice ou a prumo (com aviso). Pode fazer no fim uma passada que acompanha a superfície.
- **Acabamento 3D:** varredura em X ou nível Z, na peça inteira, nas faces escolhidas ou dentro de um contorno. Em peça STEP, respeita a tolerância digitada.
- **Usinar resto 3D:** corta só o que a fresa anterior deixou, com previsão da sobra por fresa.
- **Rotativo:** texto no cilindro, face girada no 4º eixo e 3+2 na mesa dupla. No 4º eixo, o Z sobe ao limite da máquina antes de cada giro (menos dentro do texto no cilindro).
- **Zeros no 4º eixo:** um zero só, com o giro calculado, ou um G5x por lado (até 6 no Fanuc e 4 no Siemens). O centro do giro é medido e confirmado em cada trabalho; sem isso, as operações com giro não geram.
- **Várias fixações na morsa:** cada uma com posição, bruto, zero e operações. Sai um programa só, com M00 entre elas, ou um por fixação. A sobra de uma chega na outra com a forma que ficou.
- **Zeros do Siemens:** G54 a G57 e depois G505 a G599. G58 ou G59 no Siemens trava o Gerar.
- **Árvore de operações:** grupos, cor, olho, tempo e avisos por operação. O 3D mostra a trajetória e o material tirado da operação escolhida.
- **OK e Cancelar:** as Propriedades só valem depois do OK. Operação nova nasce com os valores iniciais do usuário, ou vazia.
- **Preparação:** máquina, peça, bruto (bloco, cilindro, tubo ou STEP), zero de 9 pontos.
- **Validar:** bruto, zero, operações, ferramentas, passe em Z e sobra de material, com "Ir ao campo".
- **Conferência do percurso:** G00 no material (também com a peça girada), corte além da peça, porta-ferramenta, programa igual à trajetória calculada e descida a prumo. O que não dá para conferir aparece como "não conferido", nunca com ✓.
- **Trava:** aviso grave trava o Gerar até o usuário liberar de propósito, só para aquele programa. A liberação sai na folha de setup. Salvar nunca trava.
- **Porta-ferramenta:** o Validar acusa a operação em que ele encosta no material, quando o banco tem o Ø do porta e o balanço.
- **Siemens:** a troca de ferramenta sai com `D1`.

## Pronto: torno
- **Entrada:** DXF por camadas (FORA, FURO, FACE) ou meia seção, e perfil tirado de STEP ou STL de peça de revolução, mesmo com furos fora do centro.
- **Geometrias da peça:** faces, diâmetros e furo do centro numa lista ligada ao 3D e ao perfil; o clique preenche os campos da operação.
- **Inspecionar (também na fresa):** mostra medidas no 3D e cotas no perfil.
- **Árvore e 3D por operação,** iguais aos da fresa.
- **Operações:** Faceamento, Torneamento externo e interno, Furação, Rosca, Canal radial, Canal de face e Sangramento.
- **Geometria por operação:** trechos, limites de Z, alcance da pastilha no rebaixo e "Só o resto".
- **Compensação do raio da ponta:** no computador, no comando ou nenhuma.
- **Setup:** barra ou tubo, castanha, folga mínima, contraponto e luneta.
- **Validar:** peça, fixação, folga, alcance, alívio da rosca, balanço da barra, suporte e G00 no material, com a simulação do programa. No torno só avisa, não trava. Bruto menor que a peça trava.
- **Sequência:** tabela das operações com corte e avanço editáveis.
- **Vínculos:** ordem dos eixos no rápido de aproximação e de saída, e prolongamento da entrada e da saída do perfil. Sem mexer, o programa sai como antes.

## Comum
- Banco de ferramentas (armário) de fresa e de torno, separados. O torno tem pastilha e suporte pelo código ISO e bedame de face próprio.
- **F e T:** o F é o número da ferramenta no armário; o T é só a posição no magazine ou na torre, escolhida por peça. O CAM só gera com ferramenta do banco ativo e com os dados que o Code pede para simular.
- O programa leva o F e o comprimento de corte na linha FERRAMENTA.
- **Folha de setup:** botão abaixo do Validar; abre no navegador para imprimir ou salvar em PDF. Traz ferramentas, operações, fixação, zero e avisos.
- Armário de exemplo da fresa, com 12 ferramentas a conferir: `samples/ferramentas-fresa/`.
- Novo e Abrir perguntam antes de perder alteração.
- "Enviar ao Code para simular" leva bruto, ferramentas e fixação no pacote `.casillas-cam`.

## Arquivos
- `.casillas-job` da fresa: versões 1 a 13. Torno: versão 1, com chaves novas só quando usadas.
- Programa antigo recusa versão maior com aviso. Enquanto não há usuários, o formato pode mudar sem manter trabalho antigo.

## Limites
- Colisão, fixação e queda da peça não são garantidas.
- O porta-ferramenta é conferido como um cilindro, na grade do bruto por operação. Morsa, grampos, haste e o porta-ferramenta com a peça girada ficam sem conferência. No torno, o Validar confere o suporte.
- Cursos da máquina não são conferidos; a rotação, só com perfil que informe o limite.
- Trabalho antigo sem F, ou ferramenta sem comprimento de corte, não gera até completar o banco.
- A folha de setup mostra o material como "não informado", mesmo quando o Assist já o gravou no trabalho da fresa.
- Siemens: não há campo para escolher outro D.
- Bruto em STEP gera o programa, mas não é simulado: o bruto por operação e o Code não desenham esse bruto. IGES não abre. STEP só no desktop.
- Contorno lido da malha 3D da fresa é poligonal (arco vira trechos retos).
- Chanfro com ponta plana sai menor que o digitado.
- Canal e sangramento não compensam o raio de canto do bedame.
- O perfil do torno pelo 3D avisa o trecho que não é de revolução (rasgo, furo transversal) e o deixa de fora.
- Duas morsas ao mesmo tempo ainda não existem. Torno em dois lados também não.
- No 3D do CAM, a peça não gira com o 4º eixo (N3); no Code, gira.
- Várias fixações: o Code gira a peça no M00 quando abre o programa inteiro (o CAM grava a linha `FIXACAO 2: GIRO X-90, ...` depois do M00); "Enviar ao Code" manda só a fixação aberta.
- Não existem ainda: macho e mandrilhar próprios, ranhura, rosca fresada. Lista em `docs/transicao/CAM-operacoes-faltam.md`.

## Falta conferir
- Roteiros inteiros no `.exe`: `docs/testes/F1-roteiro.md` e `docs/testes/T1-roteiro.md`. As entregas de 24 a 30/12 foram vistas no Windows, menos os PRs 411 e 412.
- O sobremetal pequeno que passa para a fixação seguinte (SOBRA-FIXACAO-01, PR 412), no `.exe`.
- `D1` e os zeros G505 a G599 numa máquina Siemens.
- STEP real, na fresa e no torno. STEP muito grande.
- Primeira peça em máquina.

## CAM rápido da web
Formulário com retângulo ou círculo, contorno ou bolsão e texto no cilindro. Vem com valores de exemplo preenchidos. O Igor decidiu em 18/12 tirar esse cartão depois que o 4º eixo passar para o Macro (MACRO-4EIXO-01, ainda sem ficha); hoje ele continua no ar.

## Próximos passos
Ordem no [plano mestre](../PLANO-MESTRE.md); defeitos abertos na [lista única](../auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md). **Ainda não aprovada:** TORNO-BEDAME-RAIO-CAM-01, raio do bedame no canal e no sangramento.

## Código
Core `src/CncStudio.Core/Cam/` e `Cam3D/`; telas em `src/CncStudio.App/Modules/` (`JobView*` na fresa, `LatheJobView*` no torno); STEP em `src/CncStudio.Step`. Teste mestre: `CamJobGoldenTests` (8 G-codes).
