# Ficha SIM-UNICA-01: simulação única e 4º eixo
Tamanho: G, um PR com 5 fatias · **Aprovada pelo Igor em 28/12/2026**
Base: origin/dev em 25a7538 (já com o PR 394) · Ramo: ajuste-SIM-UNICA-01
Objetivo: o Code e o CAM do Windows simulam do mesmo jeito e acusam G00 no material também com a peça girada.
Ler: `docs/auditoria-engenharia-casillas/CAM/12-arquitetura-alvo.md` (seção 4), `docs/tarefas/CONFERIDOR-01.md`, `docs/tarefas/CODE-4EIXO-01.md`
Achados da auditoria: B4, D1 e D8.

## O que está errado hoje
Rodei um rascunho descartável no Core deste commit. Nenhuma tela foi aberta.

1. **O CAM dá ✓ falso com a peça girada.** Ele lê o programa sem o centro do 4º eixo, pula os cortes girados e responde "conferido, 0 G00 no material". Fiz a F1-unico girar com a broca em Z20, dentro da peça: o CAM continua com 0. A F1-lateral certa também sai "conferida" sem ter sido. A mesma leitura está na `main`. A auditoria dizia que aqui saía "não conferido"; não é o que acontece.
2. **O Code só corta a peça girada se o perfil de máquina certo estiver ativo.** Sem ele, pula os cortes e o aviso diz que simulou. O CAM do Windows não escreve o centro do eixo no programa, então o Code não tem de onde ler.
3. **Mesmo com o perfil, nenhum G00 é acusado** com a peça girada, no Code e no CAM.
4. **O Validar do CAM trata toda ferramenta como fresa de topo.** O Code usa a forma do cabeçalho (broca, esférica, chanfro). Na F1, a diferença chega a 3 mm de altura e 1.480 mm³ de material. Os G00 acusados são os mesmos.

## Decisões técnicas
**De onde vem o centro do 4º eixo**

| Situação | Centro usado | O que aparece |
|---|---|---|
| O programa traz a linha `4O EIXO` | O do programa | Conferido normal |
| Traz, mas o perfil ativo diz outro centro ou sentido | O do programa | Aviso com os dois valores. O que bate é Erro; se nada bater, fica "não conferido", nunca ✓ |
| Não traz, e o perfil tem o eixo na mesa | O do perfil, como hoje | Conferido normal |
| Não traz e não há perfil com o eixo | Zero da peça, suposto | Aviso; o que bater é "pode entrar no material", e fica "não conferido" |
| O perfil diz que o eixo é do cabeçote | Nenhum | "Não conferido" |

O programa vale mais que o perfil porque foi calculado para aquele centro. A divergência precisa aparecer porque muda a resposta: na F1-unico certa, com o centro 5 mm mais alto, 2 furos passam a bater; 5 mm mais baixo, nenhum.

**G00 com a peça girada**
- Vale a mesma regra dos 3 eixos: G00 que tira material é batida. O bloco que só gira a mesa também é conferido, com a ferramenta parada onde está.
- A ferramenta passa a valer no comprimento todo, como nos 3 eixos. Hoje só os 25 mm da ponta cortam, e isso deu um alarme falso na F1-unico, num furo de 30 mm. Com o comprimento todo, sumiu.

**O que o rascunho mostrou** (nuvem; o PC do Igor não foi medido)

| Programa | Simular hoje | Simular acusando G00 | Falso alarme |
|---|---|---|---|
| F1-unico, 9.143 movimentos | 409 ms | 368 ms | 0 |
| F1-lateral | 36 ms | 26 ms | 0 |
| fresa-3mais2 (A e C) | 58 ms | 48 ms | 0 |
| fresa-texto-cilindro | 62 ms | 72 ms | 0 |

As duas colunas não são o mesmo código: servem para mostrar que o custo é pequeno, não que ficou mais rápido. Os quatro casos errados de propósito foram acusados: descida em G00 na face girada, giro com a ferramenta baixa em bloco e na F1-unico, e furo lateral com aproximação dentro da peça.

## Fatias
1. **Uma montagem só.** `SimulationFactory.Create` passa a receber a forma das ferramentas do pacote e a posição do bruto do comentário. O `GraphicsPanel` (tela, conferência, HD e torno) e o Validar do CAM usam ela; a cópia do desktop sai. No Code nada muda; no CAM, a ferramenta passa a ter a forma certa.
2. **O centro do 4º eixo no programa.** O CAM do Windows escreve a linha `4O EIXO` quando alguma operação gira a peça: uma linha por eixo, com A, B e agora também C (3+2). Um só lugar do Core escolhe o centro pela tabela acima, e o Code usa essa escolha. O aviso "é simulado em voxels" só aparece quando for verdade.
3. **G00 acusado com a peça girada**, no simulador de voxels: movimento, giro parado e primeira descida. Voltar e avançar a simulação mantém os mesmos avisos. Vale também para bruto redondo deitado.
4. **Conferência no CAM e no Code.** O CAM simula com o giro e só dá ✓ quando simulou; batida é aviso grave e trava o Gerar, como já aprovado na CONFERIDOR-01. No Code, entra em Erros e o clique leva à linha.
5. **Teste que compara Code e CAM.** F1, F1-unico, F1-lateral, 3+2 e texto no cilindro: mesmas linhas de G00 e mesmo material nos dois, no programa certo e no errado de propósito. No fim, varredura de alarme falso nos programas de `samples/` e `tests/`.

Cabe em um PR: as fatias 1 e 2 são pequenas, e o teste da 5 depende da 3 e da 4. Se algo não fechar, paro em commit limpo.

Não há tela nova. Mudam só textos nas listas que já existem, por exemplo:
- `G00 entra no material` (linha do programa), agora também com a peça girada.
- `4º eixo: o programa usa o centro Z-25 e o perfil "Mesa B" usa Z-30. Confira antes de rodar.`
- `G00 no material: não conferido (o programa não diz onde fica o centro do 4º eixo)`

## Continua "não conferido"
- Mesa, morsa, porta-ferramenta e cabeçote contra a peça girando. O Trabalho não tem essas medidas. A linha do giro no Validar passa a dizer isso.
- Corte na peça pronta e descida a prumo em face girada.
- Eixo no cabeçote.
- Batida menor que a célula da simulação: 0,4 mm na F1, e maior em peça maior (1/320 do lado maior).
- O caminho real do giro: a simulação vai em linha reta de um ângulo ao outro. O comando pode girar pelo outro lado, conforme o parâmetro da máquina.

## Limites
Não pode mexer: geradores de percurso, movimentos do G-code, formato do `.casillas-job`, regras do torno, tela do Code web.
O Code web usa o mesmo simulador e também vai marcar o G00 com a peça girada. Não há trabalho planejado lá; só conferir que compila.
Setup salvo à mão continua valendo como hoje.
Tempo: na nuvem, no máximo + 0,5 s na F1-unico, fora da tela. Se passar, parar e avisar.

**Programas de referência que mudam**, só com a linha `4O EIXO` a mais (nenhum movimento muda): `fresa-3mais2.nc`, `fresa-texto-cilindro.nc`, `F1-lateral.nc` e `F1-unico.nc`. Os dois primeiros são do teste mestre.
**Testes que podem mudar:** `RotarySimulationTests` (exige que o corte girado não tire material), `VoxelTests` e `CamVoxel01Tests` (volume, pelo comprimento da ferramenta), `SimulationFactoryTests` (posição do bruto), `Conferidor01*Tests` e `CamAvisos01Tests` (texto e estado do que era "não conferido"). Outro: parar e perguntar.

## Pronto quando (o Igor no .exe)
1. Abrir `F1-unico.nc` no Code sem perfil de máquina: os furos laterais aparecem cortados e não há erro de G00.
2. No bloco da T7, trocar `Z60.` por `Z20.`: sem apertar play, o Code mostra Erro na linha `G0 B-90.`, e o clique leva até ela.
3. Ativar um perfil com o centro em Z-30: aparece o aviso com os dois valores.
4. Apagar a linha `4O EIXO` e deixar sem perfil: aparece "não conferido", nunca ✓.
5. No CAM, abrir `F1-lateral.casillas-job` com o perfil do 4º eixo: o Validar confere o G00. Com uma altura de aproximação dentro da peça, aparece grave e o Gerar trava.
6. F1 e T1 abrem e simulam como antes.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área. A suíte do Core com os 8 G-codes roda uma vez antes do PR (ritmo de 20/12).
- Teste existente só muda se estiver na lista acima. A Volta lista cada um.
- Um commit por fatia, com o nome dela no título; uma de cada vez. Parar em commit limpo se algo não fechar.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. F1, F1-unico e T1 no fim.
- Volta em `docs/tarefas/SIM-UNICA-01-volta.md`, com o que não deu para conferir no .exe.
