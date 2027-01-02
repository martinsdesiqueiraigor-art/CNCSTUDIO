# CAM 11: Diagnóstico técnico consolidado

Commit auditado: 0d5765b

Lista única dos achados dos três módulos. A letra diz a frente que achou: **A** CAM, **B** Code e simulação, **C** Assist, **D** arquitetura e testes. Nos caminhos, `Core/`, `App/` e `Web/` são `src/CncStudio.Core/`, `src/CncStudio.App/` e `src/CncStudio.Web/`. As provas ficam em [`provas/`](../provas/).

## Situação dos achados em 28/12/2026

**Esta seção e a coluna "Situação em 28/12" foram acrescentadas depois da auditoria.** O resto do texto é a foto de 27/12 e não muda. Conferido no `dev` 4c2638b (PR 397): leitura do código em todos, e as provas da pasta `provas/` rodadas de novo (menos a `D/skips`). Nada foi conferido em máquina real.

| Gravidade | Total | Corrigido | Em parte | Parado | Aberto |
|---|---|---|---|---|---|
| Crítica | 8 | 8 | 0 | 0 | 0 |
| Alta | 16 | 13 | 1 | 1 | 1 |
| Média | 33 | 7 | 3 | 2 | 21 |
| Baixa | 16 | 0 | 0 | 0 | 16 |
| Soma | 73 | 28 | 4 | 3 | 38 |

- **Corrigido:** o defeito não aparece mais. **Em parte:** ver a tabela abaixo. **Parado:** o Igor decidiu esperar. **Aberto:** continua como descrito.
- Todos os corrigidos já estão publicados na `main` (até o PR 389 em 27/12; do 391 ao 413 em 30/12, no PR 414). A8, D2, N1 e N2 foram corrigidos em 29/12, no PR 399. A10, B5 e B6, no PR 400. O que faltava do A5 no 4º eixo, no PR 401. N9 e N10, no PR 402. N11, N12 e N14, no PR 406. N15, no PR 407. C7 e N16 a N20, no PR 408. C8, no PR 409. N21 e N22, no PR 410.
- Alto ainda aberto: D3. C5 está parado e A5 está em parte.

| Id | O que ainda vale |
|---|---|
| A5 | No 4º eixo o Z sobe ao limite da máquina antes de cada giro (PR 400). O centro do giro é guardado e confirmado em cada trabalho, e a tela mostra até onde a quina do bruto chega (lote B2). O 3+2 segue girando na altura segura. Placa, castanhas, contraponto e dispositivo não são conferidos |
| A9 | Rampa e hélice existem. A prumo continua como opção, com aviso |
| A14 | Trava na fresa, com liberação consciente. No torno o Validar só avisa |
| A17 | Vale para o acabamento 3D de peça STEP. As outras operações seguem com 0,05 mm |
| C9 | Na peça em STEP ou STL o Assist faceia primeiro (PECA-INTEIRA-01A, PR 411). No DXF ele ainda não sugere, e o Revisar mostra o rápido no bruto |
| D5 | O nível Z entrou na F1, em Fanuc. Siemens e resto 3D seguem sem referência |
| B16 | Só o Code web, que está de lado |
| B17, C5 | Batida em morsa e porta-ferramenta: parada em 28/12. O Code diz "não conferido", e a morsa do Assist também (PR 400) |

### Achados depois da auditoria

| Id | Situação em 28/12 | Gravidade | Descrição | De onde veio |
|---|---|---|---|---|
| N1 | Corrigido (PR 399) | Alta | Assist calcula com outro material quando a biblioteca do usuário tem ordem diferente da de fábrica e Bibliotecas não foi aberta antes. | Teste no Windows, 28/12 |
| N2 | Corrigido (PR 399) | Alta | Programa com colisão aberto direto pelo arquivo fica com Erros (0) até mexer no texto. Pelo botão Abrir, acusa | Teste no Windows, 28/12 |
| N3 | Aberto | Média | No 3D do CAM, a trajetória da face girada aparece fora do lugar e a peça não gira. Na simulação do Code a peça gira | Teste no Windows, 28/12 |
| N4 | Aberto | Média | Bolsão (menos o adaptativo) recusa a fresa de raio igual ou maior que o canto: Ø10 em canto R5 | Rodado de novo em 28/12 |
| N5 | Aberto | Baixa | Entrada em hélice nos anéis de fora para dentro e no zigue-zague vira rampa em bolsão grande de cantos redondos, com aviso | Rodado de novo em 28/12: 80 × 60, canto R6 |
| N6 | Aberto | Baixa | Com o centro do 4º eixo suposto, o botão vermelho embaixo do desenho não diz que é suposto | Relatório SIM-UNICA-01 |
| N7 | Aberto | Baixa | "gouge" em inglês no estado do bruto | Teste no Windows, 28/12 |
| N8 | Aberto | Baixa | O número de camadas do desbaste 3D só atualiza ao sair do campo | Teste no Windows, 28/12 |
| N9 | Corrigido (PR 402) | Baixa | A tela inicial do CAM dizia "Nenhum perfil ativo" com um perfil ativo | Teste do lote B2 no Windows, 29/12 |
| N10 | Corrigido (PR 402) | Média | "Enviar ao Code" carregava o programa, mas a página Arquivo, Config. ou Ajuda continuava por cima. Também no Otimizador e na Macro | Teste do lote B2 no Windows, 29/12 |
| N11 | Corrigido (PR 406) | Média | Trabalho com operações e "Topo da peça em Z 0" desmarcado (a F1) não aceitava a 2ª fixação, mesmo com o topo já em Z 0. A trava olhava a caixa; agora olha onde o topo está | Teste das fixações no Windows, 29/12 |
| N12 | Corrigido (PR 406) | Alta | Trocar de Fanuc para Siemens deixava G58 e G59 no programa, e ali eles não são zeros de peça. Agora a troca limpa o zero em todas as fixações e lados e no torno, e o Gerar trava | Teste das fixações no Windows, 29/12 |
| N13 | Aberto | Média | Com várias fixações, o Code acusa G00 no material quando o rápido para bem no topo do bruto (F1 em STEP, `G0 Z2.` com bruto até Z2). O cubinho da simulação arredonda para cima. O aviso é falso, mas a folga da descida é zero | Investigado em 29/12 |
| N14 | Corrigido (PR 406) | Média | No torno em Siemens, G58 ou G59 vindo de um arquivo só dava aviso e o programa saía. Agora trava | CAM-FIXACOES-03, 29/12 |
| N15 | Corrigido (PR 407) | Média | Na 2ª fixação, ou ao sugerir de novo na mesma, o Assist repetia furos passantes e contorno já feitos, sem aviso. Agora ficam fora do plano, à vista, e dá para fazer de novo | Prova no Core, 29/12 |
| N16 | Corrigido (PR 408) | Média | Janela passante que não é redonda (quadrado de 20 × 20) não virava operação nem aviso no Assist. Agora entra no plano, e o cartão diz o raio que sobra no canto vivo | Prova da ASSIST-REPETE-01, 29/12 |
| N17 | Corrigido (PR 408) | Alta | Com a peça deitada, o Assist lia a borda menor que a peça (30 × 80 numa de 40 × 90) e sugeria um contorno que cortaria a peça, se a fresa alcançasse. Agora o contorno fica fora, com o motivo | Prova da PECA-EXATA-01B, 29/12 |
| N18 | Corrigido (PR 408) | Média | Furo inclinado até 8° era tratado como reto no CAM e no Assist. O limite agora é 0,5°, e o aviso diz o Ø e o ângulo | Prova da PECA-EXATA-01B, 29/12 |
| N19 | Corrigido (PR 408) | Baixa | Furo de lado (a 90°) era chamado de inclinado. Agora o aviso diz o lado | Prova da PECA-EXATA-01B, 29/12 |
| N20 | Corrigido (PR 408) | Média | Aviso grave falso que travava o Gerar: "o programa não é a trajetória calculada: falta um rápido", quando a fresa entra pelo furo da broca (F3, furo Ø24). O programa está certo; a leitura do conferidor pulava um rápido válido logo depois da troca de ferramenta. Dali em diante, o corte na peça ficava sem conferir. Vem da CONFERIDOR-01 | Teste do PR 408 no Windows, 29/12 |
| N21 | Corrigido (PR 410) | Média | Na simulação vista por baixo, furo passante e janela apareciam fechados, só com o contorno. O fundo do bruto era desenhado sempre inteiro. Só o desenho: o cálculo do material estava certo | Teste do PR 409 no Windows, 29/12 |
| N22 | Corrigido (PR 410) | Alta | Com duas janelas do programa abertas, a última a gravar devolvia a configuração inteira ao que ela leu ao abrir. Perdia o banco ativo e também podia perder zeros (G54 a G59), setups e máquinas mudados na outra. Agora cada janela grava só o que mudou | Teste do PR 409 no Windows, 29/12 |
| N23 | Corrigido (PECA-INTEIRA-01A, PR 411) | Baixa | Com o contorno feito em duas metades, uma em cada fixação, a medida do bruto da fixação seguinte sai maior: 94 × 144 no lugar de 90 × 140 na F3. A forma da sobra está certa, só a medida erra, e para o lado mais seguro | Prova da PECA-INTEIRA-01, 29/12 |
| N24 | Corrigido (SOBRA-FIXACAO-01, PR 412) | Média | Sobremetal pequeno no contorno por fora some ao passar para a fixação seguinte: na F3, 0,5 mm chega como zero. O corte de acabamento sai certo; o bruto mostrado, o zero pelo bruto e a conferência de rápido no material ficam errados | Pergunta do Igor sobre tratamento térmico, 29/12 |
| N25 | Corrigido (CODE-TELA-01) | Média | No Code, o painel Posição ficava parado no começo do movimento durante o play e na pausa, com a linha, o avanço e a ferramenta do movimento anterior. A linha de baixo e o desenho estavam certos | Igor, 31/12 |
| N26 | Corrigido (TORNO-CANTOS-01) | Média | No torno, raio e chanfro no fim do `G1` (`,R` `,C` `RND=` `CHR=`) não entravam no desbaste de G71, G72, G73 e CYCLE95, que desbastavam com canto vivo. No CYCLE95, sumiam também no acabamento | Igor, 01/01 |
| N27 | Corrigido (TORNO-CANTOS-01) | Média | No torno, o painel mostrava a velocidade de corte do G96 no lugar da rotação e o avanço por rotação convertido para mm/min | Igor, 01/01 |
| N28 | Aberto | Baixa | No Siemens, `CHF=`, `RNDM=`, `FRC=` e `FRCM=` não são lidos: o simulador avisa e ignora. Deixado de fora pelo Igor em 02/01 | TORNO-CANTOS-01 |

Defeito novo entra nesta tabela com o próximo número. Quem corrige muda a situação no mesmo PR.

## 1. Revisão cruzada

O coordenador reabriu os arquivos dos achados abaixo e rodou de novo as provas, sem usar o relatório do agente como evidência.

| Causa | Achados que são o mesmo problema | Gravidade | Conferência do coordenador |
|---|---|---|---|
| Arco menor que 0,001 mm vira volta inteira | A1, A7 | Crítica | Código relido e prova rodada de novo: 4 voltas e 10 mm além da parede no contorno; 12 voltas e 10,3 mm no bolsão |
| Arco de entrada não confere a parede oposta | A2 | Crítica | Código relido e prova rodada: 1 mm no rasgo 40 × 12 com Ø10 e entrada R3 |
| Varredura 3D não confere entre dois pontos | A3 | Crítica | Código relido e prova rodada: 0,13 a 0,33 mm |
| Torno não reescreve Vc e limite de rotação | A4 | Crítica | Código relido (a comparação usa só o texto "CSS") e prova rodada em Fanuc e Siemens |
| Primeira descida em rápido não é conferida | B1, B2, B3, C1, D4 | Crítica | Código relido nos dois pontos e prova rodada: 1 furo dá "✓ nenhum", 2 furos acusam só o segundo |
| Furação da peça 3D usa o topo do furo | C2 | Crítica | Código relido e prova rodada: `R-6.` dentro do bloco |
| Assist não vê que o furo só abre por baixo | C3 | Crítica | Código relido e prova rodada: `Z-24.004 R2.` numa peça de 20 mm |
| Peça girada: rápido nunca é acusado, e sem perfil nada é cortado | B4, D1 | Alta | Código relido; D1 rodado de novo: 0 removido e 0 acusados |
| Pré-furo não compara Ø nem profundidade com a fresa | A6, C4 | Alta | Código relido e prova rodada |
| Troca de lado e interferência na compensação G41/G42 | B5, B6 | Alta | Prova rodada de novo; código lido só no ponto do lado |
| Giro do 4º eixo sem ver a quina | A5 | Alta | Código relido (`SafeRadius` nunca é preenchido) e programa gerado. O choque é conta, não simulação |
| Rápido entre operações da mesma ferramenta | A12 | Alta | Prova rodada |
| DXF espelhado | A8 | Alta | Código relido e prova rodada |
| Morsa aprova degrau que entra no mordente | C5 | Alta | Código relido e prova rodada |
| `config.json` ruim vira padrão e é regravado | D2 | Alta | Código relido; não provocado na tela |
| Web publica no `main` sem depender dos testes | D3 | Alta | Fluxo relido |

Os achados médios e baixos foram conferidos só pelo agente que os achou.

### Quando cada crítico acontece

| Achado | Condição | Quem está protegido hoje |
|---|---|---|
| A1 | Trechos quase tangentes, como cantos redondos girados num DXF com 4 ou 6 casas. Com 8 casas não ocorreu nesse desenho | Nenhum dos 12 programas de referência gerados pelo CAM (F1, T1 e os do teste mestre) tem arco com início igual ao fim: varridos nesta revisão |
| A2 | Contorno por dentro ou acabamento de bolsão em rasgo estreito, com raio de entrada grande para a folga | Bolsão 60 × 40 com entrada R3: sem invasão |
| A3 | Varredura 3D ao lado de parede em pé. O desvio vem dos 0,5 mm entre pontos | Superfície suave: o teste existente passa nos pontos |
| A4 | Duas operações seguidas, mesmo T, ambas em Vc constante, com valores diferentes | Operações com ferramenta diferente, ou uma em rpm fixa |
| B1/C1 | Altura de aproximação ou segura abaixo do topo do bruto, na primeira descida depois do retorno à referência | Alturas acima do bruto: o programa está certo e o ✓ também |
| C2, C3 | Furo que não abre por cima | Furo comum, aberto em cima |

### Contradições resolvidas

| Assunto | Decisão pela evidência |
|---|---|
| Documento 02 chama o adaptativo e o resto 2D de "Validada"; o 10 diz "Parcial" | Os dois valem. O 02 fala do **percurso**, que tem teste. O 10 fala do **texto do programa**, que não tem referência em Siemens |
| B4 diz que peça girada usa voxels; D1 diz que nada é cortado | Depende do perfil de máquina. Com perfil ativo: voxels, sem acusar rápido. Sem perfil, no desktop: nada é cortado |
| C1 deixou em aberto o torno | Vale também no torno: `Core/Simulation/TurningSimulator.cs:219`, prova P18 |
| "Um motor só para web e desktop" | O motor é o mesmo; os ajustes de entrada não são (B16, D8) |
| "G00 no material" validado pela F1 | A suíte passa, mas o conferidor é o mesmo que tem o ponto cego (D4). Não serve de prova da primeira descida |

## 2. Limites de base

Não são defeitos: são escolhas que limitam o que pode ser feito depois.

1. **A peça vira triângulos na leitura.** Plano, cilindro e furo são refeitos por cálculo. Ver [03](03-motor-geometrico.md).
2. **Cada operação é calculada sozinha**, com três exceções. Ver [05](05-estoque-evolutivo.md).
3. **O CAM confere o programa com o mesmo interpretador do Code.** Erro do pós aparece; erro de leitura não. Ver [06](06-simulacao-virtual.md).
4. **Aviso grave não trava a geração** (A14). Ver [09](09-encadeamento-validacao.md).
5. **Haste, morsa e máquina não entram em nenhum cálculo de colisão.** O porta-ferramenta só é conferido no CAM, com mapa de alturas.

## 3. Achados A: CAM e geometria

| Id | Situação em 28/12 | Gravidade | Descrição | Evidência | Como reproduzir | Confiança |
|---|---|---|---|---|---|---|
| A1 | Corrigido (PR 388) | Crítica | **Arco minúsculo vira volta inteira.** Trechos quase tangentes ganham arco menor que 0,001 mm; o pós arredonda, início = fim, e o comando lê G2/G3 de 360°. Retângulo de cantos R7,35 girado 30°, DXF com 4 ou 6 casas, fresa Ø10: contorno por dentro com 3 a 4 voltas inteiras e 10 mm além da parede; bolsão com 9 a 12 e 10,3 mm. Fanuc e Siemens. Sem aviso do gerador. No torno, a compensação da ponta faz o mesmo (queda de 0,002 mm em 20 mm; 2 voltas lidas). Com 8 casas ou mais não ocorreu nesse desenho. | `src/CncStudio.Core/Cam/Contour.cs:155-168`; `src/CncStudio.Core/Cam/CamPost.cs:377-436`; `src/CncStudio.Core/Cam/LatheNoseCompensation.cs:218-228`; `src/CncStudio.Core/Cam/LathePost.cs:300-303` | Program.cs, casos P1b e P11; P1.txt, caso P1 | Confirmado rodando |
| A2 | Corrigido (PR 389) | Crítica | **Arco de entrada invade a parede oposta.** Nada confere a entrada e a saída contra o contorno. Rasgo 40×12, fresa Ø10, entrada R3: 1 mm dentro da parede, no contorno por dentro e no acabamento do bolsão. 40×16 com R8, contorno: 2 mm. Sem aviso sobre isso. | `src/CncStudio.Core/Cam/Operations.cs:291-399` | P1.txt, caso P2 | Confirmado rodando |
| A3 | Corrigido (PR 389) | Crítica | **Varredura 3D corta a peça junto de parede em pé.** Liga pontos a 0,5 mm sem conferir o meio. Esférica Ø6: de 0,13 a 0,33 mm para dentro do ressalto. Único aviso é o da crista. O teste existente só confere os pontos. | `src/CncStudio.Core/Cam3D/SurfaceFinish.cs:132-144`; `SurfaceFinishTests.Varredura_nunca_fica_abaixo_do_modelo` | P1.txt, caso P3 | Confirmado rodando |
| A4 | Corrigido (PR 388) | Crítica | **Torno ignora a nova Vc e o novo limite de rotação** quando a mesma ferramenta segue na operação seguinte em G96. Pedido: Vc 250 / 3000 rpm e depois 90 / 1200. Saiu só `G50 S3000` e `G96 S250`. O limite de segurança da segunda operação some, sem aviso. | `src/CncStudio.Core/Cam/LathePost.cs:132,157,159-163` | P3.txt, caso P7 | Confirmado rodando |
| A5 | Em parte (PRs 397, 400 e lote B2) | Alta | **Giro do 4º eixo e 3+2 ignora a quina.** Altura = face + 10; `SafeRadius` nunca é preenchido. Barra 100×100: gira em Z60 com quina a 70,7. Só com Z seguro baixo; há aviso genérico de rodar no ar. | `src/CncStudio.Core/Cam/RotaryIndexing.cs:83,92,150,173`; `src/CncStudio.Core/Cam/CamJob.cs:648-649` | P3.txt, caso P4 | Programa: confirmado rodando. Choque: por conta geométrica, não simulado |
| A6 | Corrigido (PR 391) | Alta | **Pré-furo não confere Ø nem profundidade.** Furo Ø3 com 1 mm aceito como entrada de fresa Ø10 até Z−10, sem aviso. | `src/CncStudio.Core/Cam/CamJob.cs:825-853` | Program.cs, caso P8 | Confirmado rodando |
| A7 | Corrigido (PR 388) | Alta | **Desenho válido recusado**: "O deslocamento não cabe neste contorno" em cantos redondos girados 17° (4 e 6 casas) e 30° por fora. Mesma causa do A1. Não gera, então não corta errado. | `src/CncStudio.Core/Cam/Contour.cs:155,174-178` | Program.cs, caso P1b | Confirmado rodando |
| A8 | Corrigido (PR 399) | Alta | **DXF espelhado lido no lugar errado.** O plano da entidade (210/220/230) é ignorado. Círculo com extrusão −Z em X30 é lido em X−30, sem aviso: fura no lugar errado. | `src/CncStudio.Core/Cam/DxfImporter.cs:97-134` | P3.txt, caso P9 | Confirmado rodando |
| A9 | Corrigido (PR 394) | Média | **Desbaste 3D em linhas mergulha a prumo no material cheio** em cavidade fechada (Z2 → Z−5), com aviso que diz "sobre material já retirado", classificado como lembrete. | `src/CncStudio.Core/Cam3D/SurfaceRoughing.cs:205-207`; `src/CncStudio.Core/Cam/CamWarnings.cs:519` | P3.txt, caso P10 | Confirmado rodando |
| A10 | Corrigido (PR 400) | Média | Texto no cilindro: aviso diz que o zero de Z é o centro menos o raio; o código usa centro mais o raio. Seguir o texto põe o zero no lugar errado. | `src/CncStudio.Core/Cam/RotaryWrap.cs:48,109` | Leitura | Confirmado lendo |
| A11 | Aberto | Média | Programa com eixo A cuja primeira operação é plana não escreve `A0`. Se a mesa ficou girada, corta a face errada. | `src/CncStudio.Core/Cam/CamPost.cs:457-478` | P3.txt, caso P6 | Confirmado rodando |
| A12 | Corrigido (PR 391) | Alta | **Rápido entre operações da mesma ferramenta não segue a regra "sobe, depois anda".** Sai `X92. Y7. Z40.` num bloco; na furação, o XY anda no Z baixo da operação anterior e só depois sobe. Bate se houver ressalto no caminho. | `src/CncStudio.Core/Cam/CamPost.cs:315-318,377`; `src/CncStudio.Core/Cam/CamJob.cs:636-639` | P3.txt, caso P5 | Confirmado rodando (choque depende da peça) |
| A13 | Aberto | Média | Macho sem campo de passo: nada confere F = passo × rotação. | `src/CncStudio.Core/Cam/Operations.cs:705-708` | Leitura | Confirmado lendo |
| A14 | Em parte (PR 392) | Média | Avisos "Grave" (bate, corta além da peça) não travam a geração. Decisão escrita no código. | `src/CncStudio.Core/Cam/CamWarnings.cs:11`; `src/CncStudio.Core/Cam/LatheJobValidation.cs:9` | Leitura | Confirmado lendo |
| A15 | Corrigido (PR 392) | Média | Trabalho só com DXF não tem conferência de corte além da peça (precisa da malha). É por isso que A1 e A2 podem passar. | `src/CncStudio.Core/Cam/CamStockCompare.cs:165` | Leitura | Confirmado lendo |
| A16 | Aberto | Média | Bloqueio de ferramenta fora do banco existe só na tela; `CamJobBuilder.Build` gera sem F. | `src/CncStudio.App/Modules/JobView.axaml.cs:967`; `src/CncStudio.Core/Cam/CamJob.cs:499-553` | Todas as sondas | Confirmado rodando |
| A17 | Corrigido (PR 396) | Média | Malha do STEP fixa em 0,05 mm, sem ajuste nem aviso, com tolerância de acabamento que aceita valor menor. | `src/CncStudio.Step/StepMeshReader.cs:30` | Leitura | Confirmado lendo |
| A18 | Aberto | Baixa | Macho e Mandrilhar aparecem como "em breve", mas já saem em Fanuc pela Furação. | `src/CncStudio.Core/Cam/CamPalette.cs:81-82`; `src/CncStudio.App/Modules/JobView.Props.cs:432` | Leitura | Confirmado lendo |
| A19 | Aberto | Baixa | `FacePocket.Build` e `FaceDrilling.Build` só são chamados por testes. | `src/CncStudio.Core/Cam3D/FacePocket.cs:18`; `src/CncStudio.Core/Cam3D/ModelReview.cs:10` | Busca de chamadas | Confirmado lendo |
| A20 | Aberto | Média | Siemens: `G0 G53 Z0` com D ativo pode somar o comprimento, conforme a máquina. | `src/CncStudio.Core/Cam/CamPost.cs:246,292` | Precisa de comando real | Suspeita |

## 4. Achados B: Code, estoque, simulação e gráfico

| Id | Situação em 28/12 | Gravidade | Descrição | Evidência | Como reproduzir | Confiança |
|---|---|---|---|---|---|---|
| B1 | Corrigido (PR 388) | Crítica | O Validar do CAM pode dizer "✓ G00 no material: nenhum (programa simulado)" num programa em que o rápido entra no bruto. A 1ª descida depois de G28/G53 é descartada e o movimento de índice 0 nunca é acusado (B2 + B3). Toda troca de ferramenta do pós começa com G28 (Fanuc) ou G53 (Siemens), então a primeira descida de cada ferramenta não é conferida. | `Core/Cam/CamPost.cs:292`, `Core/Execution/MachineExecutor.cs:243-249`, `Core/Simulation/MaterialSimulator.cs:297`, `Core/Cam/CamJobValidation.Simulation.cs:16`, `Core/Cam/CamWarnings.Simulated.cs:78-81` | Parte `cam3`: bruto com topo em Z+5, um furo, aproximação Z2. Com Z seguro 3, sai `G43 H2 Z3.` (2 mm dentro do bruto). Com Z seguro 50, o `G81 R2.` desce em rápido 3 mm no bruto. Nos dois casos: `RapidsInStock = []` e linha ✓. Com 2 furos só o segundo é acusado. No Siemens, parte `extra`, o mesmo caso dá `[]`. | Confirmado rodando |
| B2 | Corrigido (PR 388) | Alta | No Code, todos os movimentos do primeiro bloco com Z depois de G28/G30/G53 somem do desenho, do tempo e da conferência, sem aviso sobre a descida. | `Core/Execution/MachineExecutor.cs:243-249`, `:266-269` | Parte `nc`, P1a: `G91 G28 Z0 / G90 / G0 X50 Y40 / G43 H1 Z-5.`: sem mergulho, sem colisão, só a Info do G28. Sem o G28 (P1b), a mesma descida é acusada. | Confirmado rodando |
| B3 | Corrigido (PR 388) | Alta | G00 de índice 0 remove material e não vira colisão (fresa e torno). | `Core/Simulation/MaterialSimulator.cs:297`, `Core/Simulation/TurningSimulator.cs:219` | P2, P2b e P18. O teste `RenderingTests.G00DentroDaBarraEhColisaoMasOPrimeiroMovimentoNao` fixa isso no torno: é decisão, não descuido. | Confirmado rodando |
| B4 | Corrigido (PR 397) | Alta | Com a peça girada (A/B) ou bruto cilíndrico deitado, o material é em voxels e nenhum G00 no material é acusado. A lista de colisões é fixa e vazia, e o rápido nem retira material. | `Core/Simulation/VoxelSimulator.cs:130`, `:219-223` | Parte `nc3`, A90, Y10 Z70: em G1 o volume cai de 160000 para 135000 mm³; em G0 fica 160000, 0 colisões. Só sai o aviso genérico "não prova colisão". No CAM, o Validar diz "não conferido" (correto). | Confirmado rodando |
| B5 | Corrigido (PR 400) | Alta | Trocar G41 por G42 (ou o contrário) sem G40 mantém o lado do primeiro movimento, sem aviso. O desenho pode ficar certo e a peça errada. | `Core/Execution/PathPostProcessing.cs:188-189` | Parte `nc2`, P11b: `G41 … G42 X60` desenha em Y55 (esquerda). Pelo G42 seria Y45. | Confirmado rodando |
| B6 | Corrigido (PR 400) | Alta | Compensação não detecta interferência: degrau menor que o raio e rasgo mais estreito que a fresa geram laço ou sobrecorte sem aviso. | `Core/Execution/PathPostProcessing.cs:184-353` | P11a (degrau de 2 mm, Ø10) e P11c (rasgo de 6 mm, Ø10): nenhum diagnóstico. Só o raio de arco pequeno vira erro (`:209`). | Confirmado rodando |
| B7 | Aberto | Média | "Começar no material" só desce até o ponto mais alto da área toda. Um canto que sobrou mantém o topo antigo e a opção não faz nada, sem dizer. | `Core/Cam/CamStockStart.cs:39-86`, `Core/Cam/CamStockTimeline.cs:411-417` | Parte `cam2`: bolsão até Z-3 e outro igual até Z-9 com a opção ligada: níveis -3, -6, -9 iguais. É seguro, mas repete passe no ar. | Confirmado rodando |
| B8 | Aberto | Média | `SUPA` do Siemens é aceito calado e o movimento é feito em coordenada da peça. | `Core/Execution/MachineExecutor.cs:23` | P4: `G0 SUPA Z0` leva a ferramenta a Z0 da peça; o `G0 X90` seguinte corre em Z0. | Confirmado rodando |
| B9 | Aberto | Média | A/B/C ignora o G91 e o `IC()`: o ângulo é sempre absoluto. | `Core/Execution/MachineExecutor.cs:587-603`, `Core/Execution/MachineExecutor.Interpreter.cs:684-687` | Parte `extra`: dois `G91 G0 A90.` seguidos param em 90 (deveria ser 180); dois `A=IC(90)` também. | Confirmado rodando |
| B10 | Aberto | Média | `I=AC()/J=AC()` do Siemens é lido como incremental: programa correto dá erro ou arco errado. | `Core/Execution/MachineExecutor.Interpreter.cs:677-687` | P7: `G3 X0 Y50 I=AC(0) J=AC(0)` dá "Arco com raio zero". | Confirmado rodando |
| B11 | Aberto | Média | Ciclos de fresa G74, G76, G87 e G88: há aviso, mas o bloco vira movimento direto até o Z do fundo, no modo G00/G01 em vigor. | `Core/Execution/MachineExecutor.cs:697-700` | P9: rápido em diagonal de (50,40,50) a (20,20,-15). P9b: corte em diagonal, que tira material que a máquina não tira. | Confirmado rodando |
| B12 | Aberto | Média | G71/G72 de um bloco com `D`: o D é ignorado sem aviso e o passe fica em 1 mm. | `Core/Execution/MachineExecutor.Lathe.cs:483-492`, `Core/Execution/MachineExecutor.cs:572-575` | P13: `D3000` desenha passes de 1 mm no raio. | Confirmado rodando |
| B13 | Aberto | Média | Inteiros em milésimos com G20: divide por 1000, quando a menor unidade em polegada é 0,0001. O desenho sai 10 vezes maior. | `Core/Execution/MachineExecutor.cs:894-899` | P16: `G20 G0 X10000` dá 254 mm; o esperado é 25,4 mm. Só com a opção "milésimos" ligada. | Confirmado rodando |
| B14 | Aberto | Média | G43/H/D não são conferidos: H ausente ou diferente do T não gera aviso. G41/G42 no torno é ignorado sem aviso. | `Core/Execution/MachineExecutor.cs:689`, `:572-575`, `:1074` | P10 e P17: nenhum diagnóstico. | Confirmado rodando |
| B15 | Aberto | Média | Barra `/` sempre executada e `G54 P1` lido como G54, ambos sem aviso. | `Core/Lexing/GCodeLexer.cs:77-82`, `Core/Execution/MachineExecutor.cs:668` | P12. | Confirmado rodando |
| B16 | Parado | Média | Web e desktop podem dar resultados diferentes: a web analisa com `MachineSettings.Default`, sem zeros de peça, limites de curso, rápido da máquina, modo de inteiros e subprograma externo. | `src/CncStudio.Web/MainView.axaml.cs:1665`, `src/CncStudio.App/Settings/AppSettings.cs:420-434` | Ler os dois trechos. | Confirmado lendo |
| B17 | Parado | Média | No Code, fresa: porta, haste, morsa e grampos são só desenho durante a simulação. A faixa Conferência compara pontas de movimentos de corte com a fixação, só no desktop, e não olha os G00. | `Core/Setup/SetupReview.cs:44-97`, `src/CncStudio.App/Setup/SetupPanel.cs:358`, `Core/Scene/SimulationScene.cs:554` | Ler. No CAM há conferência do porta (`Core/Cam/CamStockTimeline.Holder.cs:39`). | Confirmado lendo |
| B18 | Aberto | Baixa | Arco com R e I/J juntos: usa o centro. No Fanuc o R prevalece. | `Core/Execution/MachineExecutor.cs:796-805` | P8: R80 é ignorado sem aviso. | Confirmado rodando |
| B19 | Aberto | Baixa | Variável vazia vale 0 (com aviso); no Fanuc real o endereço é ignorado. | `Core/Execution/Expressions/ExpressionEvaluator.cs:372-381` | Ler. | Confirmado lendo |
| B20 | Aberto | Baixa | Comentário desatualizado: a vista do trabalho diz "SEM remover material", mas mostra o bruto depois de cada operação. | `src/CncStudio.App/Modules/MillJobSceneView.cs:19-23` x `:87-90` | Ler. | Confirmado lendo |

## 5. Achados C: Assist e integração

| Id | Situação em 28/12 | Gravidade | Descrição | Evidência | Como reproduzir | Confiança |
|---|---|---|---|---|---|---|
| C1 | Corrigido (PR 388) | Crítica | **O simulador esconde o rápido no material quando ele é o primeiro movimento registrado.** O programa do CAM começa com `G91 G28 Z0`; os movimentos seguintes em X/Y ficam fora da trajetória, e o primeiro que sobra pode ser a descida em rápido da furação até o plano R. A regra só acusa rápido com índice maior que 0. Com um furo só, a lista de avisos mostra "OK: G00 no material: nenhum (programa simulado)" com a broca entrando 6 mm no bloco em rápido. Com dois furos, só o segundo é acusado. Vale para Fanuc e Siemens | `src/CncStudio.Core/Simulation/MaterialSimulator.cs:297`; `src/CncStudio.Core/Execution/MachineExecutor.cs:1015-1050`; mensagem OK em `src/CncStudio.Core/Cam/CamWarnings.Simulated.cs:78-81`. O Code usa a mesma classe (`src/CncStudio.App/Graphics/GraphicsPanel.axaml.cs:420`) | probe-C2, bloco "H": 1 furo, bruto de topo 0, aproximação −6. `RapidHits=0`, `RapidsInStock=[]`. Com 2 furos: `RapidHits=1`. probe-C3: o mesmo ciclo sem o `G28` inicial é acusado | Confirmado rodando (Core). Na tela do Code: confirmado lendo |
| C2 | Corrigido (PR 389) | Crítica | **A furação criada no CAM a partir da peça 3D usa o topo do furo como topo do corte.** Se há material acima (furo cego que abre por baixo), a aproximação nasce dentro da peça: furo com topo em −8 dá aproximação em −6 e o programa sai com `R-6`. O reconhecedor chama esse furo de passante. Junto com C1, a colisão não é acusada | `src/CncStudio.Core/Cam/JobFromGeometry.cs:551-585`; `src/CncStudio.Core/Cam/JobPart.cs:194-195`; `src/CncStudio.Core/Cam3D/HoleRecognizer.cs:63` | probe-C2, "modelo": peça Ø60 × 20 com furo Ø10 de 12 mm aberto por baixo. Gera `G98 G81 X30. Y30. Z-24.004 R-6.` | Confirmado rodando |
| C3 | Corrigido (PR 389) | Crítica | **O Assist planeja furo que só abre por baixo como passante por cima.** A profundidade é topo da peça menos fundo do furo, sem ver se há abertura em cima. A broca atravessa 8 mm de material que deveria ficar. A única nota é genérica ("1 face voltada para baixo ficou de fora"); o furo entra no plano sem ressalva. Se a comparação com a peça 3D rodar no CAM, ela acusa corte além da peça (1573 mm³ no caso equivalente feito pelo CAM) | `src/CncStudio.Core/Assist/StepPlanSource.cs:98-102` | probe-C, "C": o plano sai com `Furo Ø10 ... fundo -20` e `(…) G81 Z-24.004 R2.` | Confirmado rodando |
| C4 | Corrigido (PR 391) | Alta | **A fresa mergulha reto em material maciço depois do pré-furo.** Em furo cego grande, a ponta da broca para no fundo e sobra o cone; a fresa desce reto até o mesmo fundo. Com broca Ø22 a 10 mm e fresa Ø16, o material no raio 8 fica em −5,14, e a fresa desce até −10. Na revisão, as profundidades da broca e da fresa são campos separados e nada as compara: broca a 3 mm e fresa a 10 mm é aceito, e a fresa mergulha 7 mm no maciço | `src/CncStudio.Core/Assist/Planner.cs:601-617`; `src/CncStudio.Core/Cam/PocketOptions.cs:263-273`; `src/CncStudio.Core/Cam/CamJob.cs:822-854` (o pré-furo é aceito sem ver profundidade nem Ø); `src/CncStudio.Core/Assist/PlanReview.cs:259-330` | probe-C "D" e probe-C2 "D2": revisão Ok, programa com `G1 Z0.` e `Z-10. F917`, sem aviso do CAM | Confirmado rodando |
| C5 | Parado | Alta | **A conferência da morsa diz que nada entra no mordente quando o degrau entra.** Para bolsão ela só olha se o contorno sai do bruto; o degrau é bolsão de borda aberta e a fresa passa além do bruto | `src/CncStudio.Core/Assist/ViseCheck.cs:162-168` | probe-C "B": flange Ø100 com degrau até −16, pega 14 mm (mordente em −12). Resultado: "Nenhuma operação do plano entra no mordente". A trajetória tem 522 movimentos abaixo de −12, com a borda da fresa em Y 78 (o mordente começa em Y 52) | Confirmado rodando |
| C6 | Aberto | Média | **Alturas Z do Assist com Z0 na base.** A tela pede as alturas "na coordenada do seu zero-peça", mas o CAM mede do topo da peça e soma o deslocamento depois. Quem digita 20 (topo real com zero na base) recebe um programa 20 mm alto demais, que corta quase só no ar | `src/CncStudio.App/Modules/AssistView.Plan.cs:434`; `src/CncStudio.Core/Assist/PlanReview.cs:46-51`; `src/CncStudio.Core/Cam/JobZero.cs:27-32` | probe-C2 "A2": arruela de 20 mm. Topo 20 dá `Z15.996 R42.`; topo 0 dá `Z-4.004 R22.` | Confirmado rodando |
| C7 | Corrigido (PR 408) | Média | **Rebaixo concêntrico vira duas furações.** Ø16 × 5 sobre Ø8 sai com broca Ø16 parada com a ponta em −5; com ponta de 118° o Ø cheio chega a cerca de 0,2 mm (conta: 5 − 8/tan 59°). Nenhuma nota avisa. O reconhecedor do CAM recusa a mesma peça como "furo com degrau" | `src/CncStudio.Core/Assist/StepPlanSource.cs:98-102`; `src/CncStudio.Core/Cam3D/HoleRecognizer.cs:48-55` | probe-C "F" | Plano: confirmado rodando. Medida do rebaixo: conta, não simulada |
| C8 | Corrigido (PR 409) | Média | **Reconhecimento em lugares separados, com regras diferentes.** Furo: Assist e CAM. Bolsão: Assist, operação por face e uma versão antiga só usada em teste. O mesmo STEP dá respostas diferentes (C7) | `src/CncStudio.Core/Assist/StepPlanSource.cs:37`; `src/CncStudio.Core/Cam3D/HoleRecognizer.cs:34`; `src/CncStudio.Core/Cam/JobFromGeometry.cs:507`; `src/CncStudio.Core/Cam3D/FacePocket.cs` | Ler os arquivos; probe-C "F" | Confirmado rodando e lendo |
| C9 | Em parte (PR 393 e PECA-INTEIRA-01A; falta o DXF) | Média | **Bruto mais alto que a peça.** O Assist nunca sugere faceamento nem compara a aproximação com o topo do bruto. Com 3 mm a mais, o rápido entra no material. O CAM acusa isso, menos no caso de C1 | `src/CncStudio.Core/Assist/PlanReview.cs:241-255` | probe-C "E": 3 rápidos acusados na operação 1 | Confirmado rodando |
| C10 | Aberto | Média | **Limite de rotação único.** O perfil de máquina ativo limita o plano da fresa e o do torno; nada confere se o perfil é da máquina certa | `src/CncStudio.App/MainWindow.Modules.cs:250`; `src/CncStudio.App/Modules/AssistView.Lathe.cs:127` | Deixar o perfil da fresa ativo e planejar o torno | Suspeita (não rodado na tela) |
| C11 | Aberto | Baixa | **Placa do torno com medidas supostas no Code.** Largura e altura saem de conta fixa (mínimos 160 e 40 mm), sem aviso no objeto. Contraria "nada suposto" | `src/CncStudio.Core/Cam/CamHandoffCode.cs:125-126` | Enviar trabalho de torno com fixação ao Code | Confirmado lendo |
| C12 | Aberto | Baixa | **Mesmo T com dois diâmetros, digitado à mão.** O CAM avisa como grave, mas gera, e o Code recebe só o primeiro Ø | `src/CncStudio.Core/Cam/CamHandoffCode.cs:207-208`; aviso em `src/CncStudio.Core/Cam/CamWarnings.cs:372-376` | probe-C "G": pacote com T1 Ø10 e T1 Ø6; Ø usado: 10 | Confirmado rodando |
| C13 | Aberto | Baixa | **`docs/produtos/assist.md` difere do código:** armário ativo × todos os bancos; degrau fora × degrau planejado; "não abre furo com fresa em hélice" × opção "só fresa" com hélice | `src/CncStudio.App/MainWindow.Modules.cs:252`; `src/CncStudio.Core/Assist/StepPlanSource.cs:136`; `src/CncStudio.Core/Assist/Planner.cs:684` | Comparar os textos | Confirmado lendo |

## 6. Achados D: Arquitetura, dependências e testes

| Id | Situação em 28/12 | Gravidade | Descrição | Evidência | Como reproduzir | Confiança |
|---|---|---|---|---|---|---|
| D1 | Corrigido (PR 397) | Alta | Desktop sem perfil de máquina ativo: corte e rápido com a peça girada (A/B) são **pulados** na simulação. Nada é removido, nenhuma colisão sai, e o aviso afirma que o corte "é simulado em voxels". A web não tem esse caso: lê a linha `4O EIXO` ou supõe o centro, com aviso. Completa B4, que trata do caso com perfil. | `Core/Simulation/SimulationFactory.cs:87-92`; `App/MainWindow.axaml.cs:679-680`, `696`; `Core/Execution/MachineExecutor.cs:600`; `Web/MainView.axaml.cs:1665-1671` | `provas/D/rotary`: sem giro remove 35.160 e acusa 1 rápido; com `A90.` e sem `PartFrame`, 0 e 0 | Confirmado rodando no Core, com os mesmos ajustes do desktop; a tela não foi aberta |
| D2 | Corrigido (PR 399) | Alta | `config.json` ilegível vira configuração padrão sem aviso, e fechar o programa grava por cima. Perde zeros G54 a G59, setups, perfis de máquina e biblioteca do Assist. A gravação não usa arquivo temporário, o que facilita o arquivo cortado. | `App/Settings/AppSettings.cs:368-402`, `452`; `App/MainWindow.axaml.cs:535` | Cortar o arquivo no meio, abrir e fechar | Confirmado lendo |
| D3 | Aberto | Alta | No `main`, a versão web é publicada sem depender dos testes. | `.github/workflows/ci.yml:177` (sem `needs`) × `:99` | Ler | Confirmado lendo |
| D4 | Corrigido (PR 388) | Alta | "Sem rápido no material" dos testes F1 usa o mesmo conferidor de B1/B2/B3: a primeira descida depois de cada retorno à referência não é conferida. A suíte verde não prova essa descida. | `tests/CncStudio.Core.Tests/PecasTeste/F1Tests.cs` (`Assert.Empty(timeline.RapidNotes)`); `Core/Cam/CamStockTimeline.cs:353`; `Core/Execution/MachineExecutor.cs:243-249`; `Core/Simulation/MaterialSimulator.cs:297` | Ler; efeito já provado em B1 | Confirmado lendo |
| D5 | Em parte (PR 394) | Média | Sem G-code de referência em Siemens: 3D, chanfro, adaptativo, resto e torno comum. Sem referência em nenhum comando: nível Z e resto 3D. A peça F2 é usada em testes, mas não tem `.nc`. | `tests/CncStudio.Core.Tests/CamJobGoldenTests.cs:16-54`; `PecasTeste/F1Tests.cs`, `T1Tests.cs`; `tests/pecas-teste/F2` | Listar as operações dos trabalhos gravados | Confirmado lendo |
| D6 | Aberto | Média | Tela quase sem teste: App (45 mil linhas) tem 8 casos, só em Windows; Web C# não tem. Conta (App) e serial do PC também não. | `tests/CncStudio.App.Tests/RealWindow.cs:34-43`, `122-123` | App.trx: abortou sem resultado | Confirmado rodando |
| D7 | Aberto | Média | STEP, tela, JavaScript e firmware não rodam no CI. | `CncStudio.sln`; `ci.yml:36`; `previa.yml:26` | Ler | Confirmado lendo |
| D8 | Corrigido (PR 397) | Média | O desktop monta a simulação à mão em vez de usar `SimulationFactory.Create`. A regra do bruto redondo já é diferente. | `App/Graphics/GraphicsPanel.axaml.cs:371-420` × `Core/Simulation/SimulationFactory.cs:144-187` | Comparar | Confirmado lendo; diferença de resultado não medida |
| D9 | Aberto | Média | **Licença:** web sem aviso de terceiros para Avalonia, AvaloniaEdit, SkiaSharp, HarfBuzz e .NET. | `Web/wwwroot`: só `lib/` tem licença | Buscar | Confirmado lendo |
| D10 | Aberto | Média | **Licença:** aviso do desktop com itens "a confirmar", e o teste aceita esse texto como preenchido. | `App/THIRD-PARTY-NOTICES.md:20-24`, `2361-2412`; `ThirdPartyNoticesTests.cs:36-45`, `96-97` | Ler | Confirmado lendo |
| D11 | Aberto | Média | **Licença:** OpenCASCADE (LGPL) dentro do `.exe` único dificulta a troca da biblioteca pelo usuário. Decisão jurídica. | `ci.yml:82-88`; `App/THIRD-PARTY-NOTICES.md:5-10` | Ler | Suspeita |
| D12 | Aberto | Média | OcctNet.Wrapper 0.1.1 é a única porta do STEP e tem origem pouco clara: autor genérico, sem endereço do projeto, binários prontos. | `App/THIRD-PARTY-NOTICES.md:2361-2363`; `.nuspec` do pacote | Ler | Confirmado lendo |
| D13 | Aberto | Baixa | Programa, trabalho do CAM e pacote gravados direto, sem arquivo temporário. O banco de ferramentas já faz certo. | `App/MainWindow.axaml.cs:297`; `App/Modules/CamView.axaml.cs:419`; `CamHandoffCode.cs:381` × `Core/Cam/ToolBankStore.cs:69-70` | Ler | Confirmado lendo |
| D14 | Aberto | Baixa | Teste desligado com motivo vencido: o corpo dá 0 rápidos hoje. | `tests/CncStudio.Core.Tests/PecasTeste/T1Tests.cs:84` | `provas/D/skips` | Confirmado rodando |
| D15 | Aberto | Baixa | O resumo do CI mostra 0 não executados com 2 testes desligados. | `ci.yml:49`; `Core.trx` traz `notExecuted="0"` | Abrir o `.trx` | Confirmado rodando |
| D16 | Aberto | Baixa | Validar diz "Ok: Rosca com alívio" numa peça sem canal de alívio: a conferência só procura ressalto. | `Core/Cam/LatheJobValidation.Reach.cs:85-134` | T1 sem a operação "CANAL ALIVIO" | Confirmado rodando |
| D17 | Aberto | Baixa | 3 testes repetidos, 2 que não conferem quase nada e 1 com nome que promete tempo e não confere. Custo dos repetidos: menos de 0,1 s. | Documento CAM/10, item 7 | Comparar | Confirmado lendo |
| D18 | Aberto | Baixa | Variáveis `F1_REGRAVAR` e `T1_REGRAVAR` fazem o teste comparar a referência com ela mesma. | `PecasTeste/F1Part.cs:42`; `T1Part.cs:35` | Ler | Confirmado lendo |
| D19 | Aberto | Baixa | CI com `wrangler@3` e Inno Setup sem versão presa; comentário de 14 dias e valor de 3 dias. | `ci.yml:114`, `239-246`; `previa.yml:55`, `79`, `107` | Ler | Confirmado lendo |
| D20 | Aberto | Baixa | Ciclos entre pastas do Core (`Cam` com `Cam3D`, `Simulation` com `Scene` e outros) impedem separar bibliotecas. | Documento CAM/01, item 4 | Ver os `using` | Confirmado lendo |

## Questões pendentes

- A1 em contornos vindos de STEP ou STL: não medido. Os programas da F1 (peça com 3D) não mostram o caso.
- A2 no chanfro: usa a mesma rotina, não foi rodado.
- A20 (Siemens, `G53` com D ativo) e C10 (um só limite de rotação) são suspeitas.
- Regras de comando real citadas em B não foram conferidas em manual nem em máquina.
