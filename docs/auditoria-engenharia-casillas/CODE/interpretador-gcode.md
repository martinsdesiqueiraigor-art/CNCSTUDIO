# Interpretador de G-code

Commit auditado: 0d5765b

Caminhos abreviados: `ME` = `src/CncStudio.Core/Execution/MachineExecutor.cs`; `ME.Int`, `ME.Dri`, `ME.Lat`, `ME.SLat` = arquivos parciais `.Interpreter`, `.Drilling`, `.Lathe` e `.SiemensLathe`. Provas P1 a P18: `nc` e `nc2` do programa de prova `provas/B/Program.cs`.

## Etapas

| Etapa | Classe | O que faz |
|---|---|---|
| Palavras | `GCodeLexer` | Lê linha a linha. `;` é fim de bloco no Fanuc e comentário no Siemens. `( )` é comentário só no Fanuc. `/` é descartado e o bloco sempre roda (`src/CncStudio.Core/Lexing/GCodeLexer.cs:77-82`) |
| Blocos | `GCodeParser.Parse` | Texto não reconhecido vira Erro, mas o resto da linha continua (`src/CncStudio.Core/Parsing/GCodeParser.cs:84-87`) |
| Execução | `MachineExecutor` | Um bloco por vez, com modais, variáveis e subprogramas |
| Pós-processo | `PathPostProcessing` | Cantos `,R` `,C` `RND` `CHR` e G41/G42 |

Proteções: 5 milhões de blocos, 10 milhões de movimentos e 32 níveis de subprograma (`ME.Int:92` e seguintes).

## O que acontece com código desconhecido

| Caso | Resultado | Prova |
|---|---|---|
| G inteiro não suportado (ex.: G31) | Aviso "não é suportado e foi ignorado". **Os eixos do bloco se movem no modo em vigor** (`ME:713`) | P9c: `G31 Z-5` desceu em G00 |
| G10, G52, G92 no Fanuc | Aviso e movimento suprimido (`ME:708-711`) | P12 |
| G com decimal (G54.1, G12.1) | Aviso e ignorado (`ME:622-626`) | P9c, P12 |
| M não suportado | Aviso (`ME:738`) | P9c |
| Palavra desconhecida, Fanuc | **Erro** "a máquina pararia com alarme" (`ME:428-432`) | `UnknownWordTests.Fanuc_UnknownWord_IsError` |
| Palavra desconhecida, Siemens | Aviso (`ME:436`) | `UnknownWordTests.Siemens_UnknownWord_IsWarning` |
| Endereço U, V, W na fresa | Aviso, sem simulação | P9c |

## Códigos G: fresa e geral

"Certo" quer dizer: bate com o esperado no teste citado. Não é prova em máquina.

| Código | Estado | Classificação | Detalhe e prova |
|---|---|---|---|
| G00, G01 | Suportado | Validada | `MachineExecutorTests.MovimentoEAvancoSaoModais` |
| G02, G03 | Suportado, centro ou raio | Validada, com ressalva | `ArcoPorRaioPositivoFazOMenorCaminho`, `ArcoPorRaioNegativoFazOMaiorCaminho`, `Siemens_ArcoPorCr`. Com R e I/J juntos usa o centro (`ME:796-805`, B18) |
| G04 | Conta no tempo | Validada | `StatisticsTests.G04FanucSomaSegundosEMilissegundos` |
| G17, G18, G19 | Suportado | Parcial | G18 testado em `ArcoNoPlanoG18UsaIK`. Compensação só no XY |
| G20/G21; G70/G71 Siemens | Suportado | Parcial | `PolegadasG20ConvertemParaMm`. Polegada com milésimos sai 10 vezes maior (B13) |
| G28, G30, G53 | Não desenhado. O primeiro bloco com Z depois também some (`ME:243-249`) | Parcial | `G28ComZDeixaOZDesconhecidoAteOProximoZ` fixa esse comportamento. Ver B2 |
| G40, G41, G42 | Suportado na fresa | Parcial | `CornerAndCompensationTests`. Ver seção abaixo |
| G43, G44, G49 | **Aceito calado, sem efeito** (`ME:689`) | Parcial | H nunca é conferido (B14) |
| G54–G59 | Suportado; zeros não informados = 0 | Validada | `ZeroDePecaG55DeslocaODesenho`. Sem zeros digitados, peças em G54 e G55 ficam sobrepostas |
| G54 P1 | Lido como G54, sem aviso | Errado | P12 (B15) |
| G9, G60, G61, G64 | Calado | Não validada | Não muda o desenho |
| G68/G69, G15/G16, G50/G51 | Aviso; **o movimento segue sem girar ou escalar** | Ausente | P12 |
| G73, G81–G86, G89 | Suportado; G86 desenhado como furo direto | Validada (G81, G73, G83, G84, G85, G89) | `DrillingCycleTests`. G82: `StatisticsTests.G82EsperaNoFundoDeCadaFuro` |
| G74, G76, G87, G88 | Aviso; **o bloco vira movimento direto ao fundo** (`ME:697-700`) | Errado | P9, P9b (B11) |
| G90, G91 | Suportado em X, Y, Z | Parcial | `IncrementalG91SomaNaPosicaoAtual`. Não vale para A/B/C: prova `extra` (B9) |
| G98, G99 | Suportado | Validada | `DrillingCycleTests.G99RetornaAoPlanoR` |

## Códigos G: torno Fanuc

Só o **sistema A** de códigos G é lido (`ME.Lat:55`). O programa é torno quando há sinal de torno e nenhum de fresa; na dúvida, fresa (`src/CncStudio.Core/Execution/MachineKind.cs:31`).

| Código | Estado | Classificação | Prova |
|---|---|---|---|
| X em diâmetro, U, W | Suportado | Validada | `LatheTests.XEmDiametroViraRaioEUWSaoIncrementais` |
| G32, G33 | Suportado | Parcial | `G33ComPassoK` |
| G50 S, G96, G97, G98, G99 | Suportado | Validada | `VelocidadeDeCorteConstanteDependeDoDiametroELimite`, `AvancoPorRotacaoUsaARotacao` |
| G70, G71, G72, G73 | Suportado em 2 blocos | Validada | `G71DesbastaEmPassesSemInvadirOPerfil`, `G72DesbastaEmPassesDeFace`, `G73RepeteOPerfilAproximandoACadaPasse` |
| G71/G72 de 1 bloco com D | D ignorado, passe de 1 mm, sem aviso | Errado | P13 (B12) |
| G74, G75 | Suportado; alívio lateral não desenhado | Parcial | `G74FuraEmBicadasNaFace`, `G75FazCanaisDeslocandoEmZ` |
| G76, G92 | Suportado | Validada | `G76GeraUmPasseDeRoscaPorProfundidade`, `G92RoscaUsaPassoPorRotacao` |
| G90, G94 | Suportado | Validada | `G90RepeteOCicloAcadaNovoX`, `G94FaceiaEmX` |
| G41, G42 | Ignorado **sem aviso** (`ME:1074`) | Ausente | P10 (B14) |
| G80–G89 | Aviso, movimento suprimido (`ME.Lat:101`) | Ausente | Lido |
| Ângulo direto (`G1 X A45`) | Não suportado; cai no eixo rotativo | Ausente | Lido |

Profundidade do passe da rosca no G76: `d(n) = Δd · √n`, em que `Δd` é a primeira passada e `n` o número do passe (`ME.Lat:597`; `LatheTests.ProfundidadesDoG76CrescemComRaizQuadrada`).

## Códigos M

| Código | Tratamento |
|---|---|
| M0, M1, M3, M4, M5, M7, M8, M9, M19 | Aceitos, sem efeito na geometria. Corte com fuso parado não é avisado (P17) |
| M6 | Troca a ferramenta |
| M2, M30 | Fim. Blocos depois geram aviso |
| M98, M99 | Subprograma Fanuc |
| M17 | Retorno Siemens |
| Demais | Aviso |

## Siemens

| Recurso | Estado | Classificação e prova |
|---|---|---|
| CYCLE81, 82, 83 e MCALL | Suportado | Validada: `Siemens_Cycle81NaPosicaoAtual`, `Siemens_McallFuraEmCadaPosicao`, `Siemens_Cycle83ComDegressao` |
| CYCLE95, CYCLE97 | Suportado no torno | Parcial: `Cycle95ComRotulosDesbastaEAcaba`, `Cycle97FazNrcPassesMaisAcabamentoEVazio`. Várias entradas repetem o mesmo caminho (`ME.SLat:221-233`) |
| Outros CYCLE | Aviso, não desenhados | Ausente |
| TRANS, ATRANS, G58, G59 | Suportado | Validada: `Siemens_TransDeslocaSemMover`, `Siemens_G58TrocaEG59SomaSoNoEixoEscrito` |
| ROT, MIRROR, SCALE | Aviso, sem efeito | Ausente |
| IC(), AC() em X, Y, Z | Suportado | Validada: `Siemens_ParametrosREIcAc` |
| IC(), AC() em I, J, K, A, B, C | Lido como valor simples | Errado: P7 (B10), prova `extra` (B9) |
| DC() | Erro, linha ignorada | Ausente: P14 |
| SUPA | Aceito calado, movimento em coordenada da peça | Errado: P4 (B8) |

## MCS série 500 (torno)

`McsTranslator.Translate` (`src/CncStudio.Core/Dialects/McsTranslator.cs:68`) escreve ISO de torno com o mesmo número de linhas, e o resto segue o caminho Fanuc.

| Ciclo | Tradução |
|---|---|
| 22 canal | G75, só canal reto; com ângulo, raio ou chanfro: aviso e ignorado |
| 23 furação | G74 |
| 24 desbaste | G71 e/ou G70 pelo perfil `LBS SET n` |
| 33 rosca | G76, com número de passes exato |
| 1, 3, 4, 34 e outros | Aviso "ainda não é simulado" e ciclo ignorado. No 4 (zero peça), o que vem depois fica sem o deslocamento |
| REP em sub-rotina | Aviso; desenhada uma vez |

Classificação: **Parcial**. `Mcs01Tests` (21) e `McsSyntaxTests` (6) passaram.

## Macros e subprogramas

- Fanuc: `#`, IF, GOTO, WHILE, G65, M98/M99 e #3000. Validada por `InterpreterTests` (25) e `MacroInterpreterTests` (12). G66 dá aviso e é ignorado (`ME.Int:876`).
- Siemens: R, DEF, IF, WHILE, FOR, LOOP, REPEAT, rótulos e subprograma por nome. Validada pelos mesmos testes. Vetor em DEF não é suportado.
- Subprograma não encontrado é Erro (`InterpreterTests.SubprogramaInexistenteEhErro`). Arquivo externo só com `LoadSubprogram`, que a web não passa.
- Variável vazia vale 0 com aviso (B19).

## Compensação G41/G42

O raio usado é metade do Ø da ferramenta, não o valor do corretor D (`ME:1071-1086`). Canto externo ganha arco; canto interno é a interseção das retas.

| Caso | Resultado |
|---|---|
| Contorno externo, interno, G42, arco | Validada: `G41EmContornoExternoGanhaArcosNosCantos`, `G41EmContornoInternoAparaOsCantos`, `G42InverteOLado`, `ArcoCompensadoMudaORaio` |
| Arco menor que a fresa | Erro: `FerramentaMaiorQueOArcoEhErro` |
| Sem Ø | Aviso e desenha o programado |
| Degrau menor que o raio, rasgo estreito | **Sobrecorte sem aviso** (B6) |
| G41 para G42 sem G40 | **Lado errado sem aviso** (B5) |

## Números sem ponto

`X10` vale 10 mm por padrão, sem aviso. Há a opção de milésimos (`MachineExecutorTests.FanucInteirosEmMilesimosQuandoConfigurado`), mas a web usa sempre o padrão.

## Ideia para o TO-BE

- Bloco com G não suportado e eixos: não mover, ou marcar o trecho como não confiável.
- Aviso único para `/`, H diferente de T e G41/G42 no torno.

## Questões pendentes

- A prioridade de R sobre I/J, a unidade mínima em polegada e o alarme de interferência não foram conferidos em manual nesta auditoria.
- Sistemas B e C de códigos G do torno: não há seletor na busca; não foi testado o que um programa desses mostra.
