# Ficha PECA-EXATA-01B: um reconhecimento só para o CAM e o Assist, com nome por região
Tamanho: G, em dois PRs · Modelo: Opus 5.6 nas fatias 1 a 5, Sonnet 5.6 na 6 e no teste de tela
Base: origin/dev em af304ed (PR 407 dentro) · Ramos: `ajuste-PECA-EXATA-01B1` e `ajuste-PECA-EXATA-01B2` · Pasta: C:\Projetos\_worktrees\<ID>
Objetivo: CAM e Assist lerem a peça pela mesma regra, com o mesmo nome para cada região, por onde ela abre e o porquê de cada escolha.
Ler: `docs/ARQUITETURA.md`, `docs/tarefas/ASSIST-REPETE-01-volta.md`, `docs/auditoria-engenharia-casillas/ASSIST/reconhecimento-geometrico.md`
Imagens: `docs/mockups/PECA-EXATA-01B-1-sugerir.png`, `-2-virada.png` e `-3-cam.png` (tela real com a F1, com a mudança montada por cima)

**Situação em 29/12:** ficha e imagens aprovadas pelo Igor. O PR 1 (408) passou no `.exe` e está no `dev` (`PECA-EXATA-01B1-volta.md`). O PR 2 (409) passou nos 9 passos no `.exe` e está no `dev` (`PECA-EXATA-01B2-volta.md`). Funciona só com a malha (STEP ou STL).
**Peça-teste (Igor, 29/12):** nesta etapa, testes novos, fotos e roteiro usam só a F3 (`tests/pecas-teste/F3`, só STEP, cantos internos R5). Onde esta ficha pede a F1 para isso, vale a F3. Os testes antigos com a F1 continuam.

## O que foi conferido (rodado no Core em 29/12)
| Caso | Hoje | Defeito |
|---|---|---|
| Bolsão aberto de um lado (F1, 20 × 15) | O CAM faz; o Assist deixa fora | C8 |
| Rebaixo Ø16 × 5 sobre furo Ø8 | O Assist sugere duas brocas; o CAM recusa os dois furos | C7, C8 |
| Furo inclinado | Até 8°, os dois tratam como reto. A 5°, o CAM oferece furação Ø10 passante. A 9°, os dois recusam | novo |
| Janela passante 20 × 20 | Some do plano sem aviso | N16 |
| F1 virada 180° | Furos cegos e Ø40 aparecem como "fechados por cima"; os três bolsões e o degrau viram só "7 faces voltadas para baixo" | da ASSIST-REPETE-01 |
| Furos de lado da F1 (Ø6) | Aviso de "inclinados", mas estão a 90° | novo |
| **F1 deitada** | **O contorno sugerido é menor que a peça: 30 × 80 numa peça de 40 × 90, e 110 × 30 numa de 120 × 40. Com uma fresa que alcance a altura, o Assist sugere a operação, que cortaria a peça** | **novo, grave** |

Nos furos retos da F1, a malha dá no máximo 0,003° de erro. O limite de 0,5° tem folga.

## Regras
**Região:** parte da peça que se usina junto: degrau, bolsão, rebaixo, janela, furo ou grupo de furos iguais. O contorno da peça continua à parte.

**Nome:**
- Sai da peça como está no arquivo, não da posição na morsa. Por isso não muda ao virar nem ao trocar de fixação.
- Furo e rebaixo redondo levam o Ø: "Furos Ø9 (4)", "Rebaixo Ø40". Bolsão, degrau e janela levam número, do menor para o maior: "Bolsão 2". Com um só na peça, o degrau e a janela ficam sem número.
- É o mesmo na árvore do CAM, no Sugerir e no Revisar.
- **Renomear** vale nos dois. O nome digitado é gravado no trabalho, preso ao lugar da região na peça.
- Fundo plano que não se encaixa em nada: "Região sem nome, conferir". Aparece e fica fora do plano.
- Se o arquivo da peça mudar, a numeração pode mudar. O nome digitado só fica se a região for achada no mesmo lugar; se não for, a tela avisa.

**Por onde abre:** por cima, por baixo ou por um lado (X+, X−, Y+, Y−), na posição atual. É calculado para os seis lados da peça e já serve ao plano da peça inteira, que vem depois.

**Por quê:** uma linha por cartão, só com a regra que o Assist usou de verdade (Ø, alcance, canto, o que cabe). Não fala de rigidez nem de potência, que ele não calcula.

## Fatias
| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| **PR 1 (01B1)** | | |
| 1. Modelo da peça e regiões | Contorno menor que a peça deixa de ser sugerido: fica fora, com aviso. No mais, nada muda na tela | Opus 5.6 |
| 2. Furos por uma regra só | Rebaixo igual nos dois. No Assist, a fresa abre o rebaixo com fundo plano e a broca faz o furo a partir dali. Mais de 0,5° é inclinado, com Ø e ângulo no aviso. Furo de lado diz o lado | Opus 5.6 |
| 3. Bolsões, degraus e janelas | O Assist sugere o bolsão aberto e a janela passante | Opus 5.6 |
| **PR 2 (01B2)** | | |
| 4. Peça virada | O que não abre por cima aparece com nome, por onde abre e se já foi feito (imagem 2) | Opus 5.6 |
| 5. Nomes e porquê na tela | Imagens 1 e 3, com Renomear | Opus 5.6 |
| 6. Fechamento | F1 gerada e simulada, documentos em dia | Sonnet 5.6 |

São dois PRs para o Igor testar primeiro o que muda o plano e depois o que muda a tela. O segundo começa com o primeiro no `dev`.

**Cuidados na execução:**
- **Maior risco, medir na fatia 1:** olhando de lado, a parede de um degrau também parece um fundo. Uma região não pode sair duas vezes, com dois nomes. Provar os mesmos nomes nas seis posições da F1 e da peça REPETE. Se não fechar, parar e avisar antes da fatia 2.
- Ler os seis lados não pode travar a tela: até 1 s a mais na F1, fora dela.
- Bolsão aberto com outra parte da peça no caminho da saída: fora, com aviso (regra que o CAM já tem).
- A janela vai até a espessura, como o contorno hoje. Nos cantos vivos sobra o raio da fresa, e o cartão diz isso.
- Já usinado continua pedindo duas provas. Operação 3D não conta como prova: aparece "Confira".
- No DXF nada muda, nem os nomes.

## Limites
Pode mexer: `src/CncStudio.Core/Assist/`, `src/CncStudio.Core/Cam3D/`, `JobFromGeometry.cs`, `PocketLoopReport.cs`, a leitura e a gravação do trabalho (só o campo dos nomes), `JobView*` (quem lê a peça, árvore e painel) e `AssistView*`.
Não pode mexer: percursos, fixações, zeros, pós, Code, torno, workflows.
**Muda no formato:** um campo opcional no `.casillas-job`, com os nomes digitados. Sem nome digitado, o arquivo sai igual ao de hoje. Tem teste próprio.

**Testes autorizados a mudar** (com o OK desta ficha):
- `AssistStepF1Tests.Bolsao_aberto_fica_fora_com_aviso`: passa a esperar o bolsão no plano.
- `AssistStepF1Tests`: `Plano_da_F1_usa_as_ferramentas_do_armario_na_ordem_certa` e `Aplicado_no_CAM_gera_sem_erro_e_deixa_o_bolsao_no_fundo_do_modelo` ganham a operação nova, e a ordem anda.
- **Novo pedido:** `HoleRecognizerTests.Furo_com_degrau_fica_de_fora_com_a_razao`. Ele exige que o CAM recuse o furo com rebaixo, o contrário do que esta ficha faz.

Se outro teste existente quebrar, parar e perguntar.

## Pronto quando (o Igor no .exe)
PR 1:
1. F1 em STEP: o bolsão aberto aparece em Sugerir, e o programa gera e simula sem rápido no material.
2. Furo Ø8 com rebaixo Ø16 × 5: CAM e Assist dizem a mesma coisa, e a simulação mostra o fundo plano.
3. Furo a 5°: nem o CAM nem o Assist sugerem furação, e o aviso diz Ø10 e 5°.
4. Placa com janela 20 × 20: a janela entra no plano.
5. F1 deitada: não sugere contorno, e diz por quê.

PR 2:
1. F1: os nove nomes da imagem 3 são iguais no CAM e no Assist.
2. F1 virada 180° noutra fixação: os nomes não mudam, e a lista da imagem 2 mostra o que já foi feito e o que falta.
3. Renomear "Bolsão 2", salvar, fechar e abrir: o nome volta nos dois.
4. Cada cartão com estratégia escolhida mostra o porquê.

Nos dois: DXF e os 8 G-codes de referência saem iguais aos de antes.

## Decisões já tomadas
- Um reconhecimento só, e nome fixo com o porquê nesta etapa (Igor, 29/12).
- Os três testes de `AssistStepF1Tests` podem mudar (Igor, 29/12).
- Fora desta etapa, cada um com ficha própria: plano da peça inteira com faceamento, regras da oficina, comparar dois planos, chanfro e raios exatos.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 no fim de cada PR; fotos só com ela.
- Cada PR atualiza o PLANO-MESTRE, a ARQUITETURA, `docs/produtos/assist.md` (C13) e a lista de defeitos: C7, C8, N16 e os novos desta ficha. O primeiro também corrige o N15, que já está no `dev` e passou no `.exe`, mas ainda aparece como rascunho.
- Volta em `docs/tarefas/PECA-EXATA-01B1-volta.md` e `01B2`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
