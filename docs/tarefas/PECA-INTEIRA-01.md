# Ficha PECA-INTEIRA-01: o Assist planeja a peça inteira
Tamanho: G, em três PRs · Modelo: Opus 5.6 no Core e na tela, Sonnet 5.6 no fechamento e no teste de tela
Base: origin/dev em 83dd516 (PR 410 dentro) · Ramos: `ajuste-PECA-INTEIRA-01A`, `01B` e `01C` · Pasta: C:\Projetos\_worktrees\<ID>
Objetivo: um plano só, do bruto à peça pronta, dividido pelas fixações na morsa e, depois, pelos giros do 4º eixo.
Ler: `docs/ARQUITETURA.md`, `docs/tarefas/PECA-EXATA-01B2-volta.md`, `docs/tarefas/CAM-FIXACOES-02-volta.md`
Imagens: `docs/mockups/PECA-INTEIRA-01-1-preparar.png`, `-2-fixacao-1.png`, `-3-fixacao-2.png` e `-4-fixacao-3.png` (tela real com a F3, com a mudança montada por cima)

**Situação em 29/12:** ficha, imagens e as três recomendações aprovadas pelo Igor. PR 1 (01A, PR 411) mesclado no `dev` por ordem do Igor, com o relatório em `PECA-INTEIRA-01A-volta.md`. O teste na tela foi dispensado por ele: os 5 passos no `.exe` não foram vistos.
**Peça-teste:** só a F3, com bruto de 144 × 94 × 34 (2 mm de sobra em cada lado, em cima e embaixo).

## O que foi conferido (rodado no programa em 29/12, sem mudar nada nele)
| Hoje, com a F3 e a sobra de 2 mm | Efeito |
|---|---|
| O Assist não sugere facear | Cinco operações descem 2 mm a prumo em material cheio |
| O contorno da fixação 1 vai até Z-30, e o bruto acaba em Z-32 | Só sobram 2 mm para a morsa pegar |
| Na fixação 2, os furos, a janela e o contorno voltam ao plano | O Assist vê a sobra de baixo e pede para facear antes, mas não faceia |
| "Furos Ø8 (2), 25 mm · 1 de 2" em dois cartões | São dois furos diferentes, e o texto parece dizer "o primeiro" |

**A divisão em três fixações já funciona no CAM.** Montei à mão o plano das imagens: nas fixações 1 e 2, com o faceamento e o contorno dividido, não houve aviso grave, rápido no material nem corte na peça, e as descidas a prumo da fixação 1 sumiram. A fixação 3 ficou sem operação, porque o banco da F3 não tem broca Ø6. Por isso o programa com as três ainda não foi gerado.

**Defeito achado (N23):** depois do contorno feito em duas metades, o CAM mostra o bruto da fixação 3 com 94 × 144, e o certo é 90 × 140. A forma da sobra está certa; só a medida está errada.

## Regras
1. **Lados:** a fixação 1 é a posição em que a peça está no Trabalho. Cada região sai na primeira fixação em que abre por cima. Só entra outra fixação se faltar região, contorno ou sobra para facear.
2. **Ordem:** topo, depois a peça virada 180°, depois os lados em pé.
3. **Faceamento:** com sobra em cima, é a primeira operação da fixação e cobre o bruto todo, não só a peça. Usa a maior fresa de facear ou de topo do armário. Dá para recusar.
4. **Contorno:** para acima do mordente, na folga digitada. A fixação seguinte termina e passa 1 mm da emenda.
5. **Já usinado:** o plano olha a sobra depois do faceamento previsto. Assim, o que foi feito na fixação 1 não volta na 2.
6. **Pega e aperto:** o usuário digita a pega. O Assist mostra se cabe na morsa e quantos mm os mordentes encostam em X e em Y. Sem a pega, avisa que não sabe até onde o contorno desce, e o Aplicar espera.
7. **O que não sai:** aparece com o motivo. Fixação sem nenhuma operação possível não é criada.
8. **Aplicar:** cria as fixações de uma vez. A posição, o zero e o G5x de cada uma ficam para o usuário confirmar, como hoje. Nada é suposto.
9. **Texto dos furos:** no lugar de "1 de 2", "só o do Rebaixo Ø16 nº 1". Sem região vizinha, a posição: "só o de X102 Y72".
10. **"Só esta fixação"** continua, também com o faceamento.

## Partes
| Parte | O que o Igor ganha | Quem faz |
|---|---|---|
| **PR 1 (01A): facear** | | |
| 1. Faceamento | Primeira operação quando há sobra, em qualquer fixação | Opus 5.6 |
| 2. Já usinado depois de facear | Na fixação 2, os furos e a janela não voltam | Opus 5.6 |
| 3. Texto dos furos e medida da sobra (N23) | Cartões claros e bruto certo na fixação 3 | Opus 5.6 |
| **PR 2 (01B): peça inteira na morsa** | | |
| 4. Divisão por fixação | O plano das três fixações, com o contorno dividido | Opus 5.6 |
| 5. Telas | Imagens 1 a 4, e o Revisar separado por fixação | Opus 5.6 |
| 6. Aplicar | Fixações criadas de uma vez, um programa com M00 | Opus 5.6 |
| **PR 3 (01C): giros do 4º eixo** | Divisão por giro. Antes do código, imagem própria e a prova de que o CAM fura inclinado na F3 | Opus 5.6 |
| Fechamento de cada PR | Documentos, fotos e teste no `.exe` | Sonnet 5.6 |

Cada PR começa com o anterior no `dev`. O PR 1 já serve sozinho.

## Decisões do Igor
| Pergunta | Recomendação |
|---|---|
| Por qual lado começar? | Pelo topo, a posição em que a peça já está no Trabalho. Para começar por baixo, é só virar a peça antes |
| Por onde prender? | O Assist mostra quanto encosta em X e em Y e já marca o maior que cabe na morsa. O usuário pode trocar. Na F3 virada, com pega de 20: 12 mm em X e 6 mm em Y |
| Quando usar o 4º eixo? | Só quando o usuário escolher em Preparar. O padrão é a morsa |

**4º eixo na F3:** com o eixo ao longo do X, os dois furos inclinados ficariam de frente num giro, pela geometria. O furo Ø6 do lado X− não. Hoje o CAM não junta giro e várias fixações no mesmo trabalho, então a F3 inteira pediria dois trabalhos.

## Limites
Pode mexer: `src/CncStudio.Core/Assist/`, `AssistView*`, a criação de fixações pelo Assist em `JobView*` e `CamView`, `CamFixtures.cs` (só a medida da sobra) e o banco da F3 (ganha a broca Ø6).
Não pode mexer: percursos, pós, Code, torno, workflows, formato do arquivo.
Fora: chanfro, batida na morsa (parada pelo Igor, continua "não conferida"), acabamento 3D, duas morsas, DXF.
Testes autorizados a mudar: nenhum. Se um quebrar, parar e perguntar.

**Riscos, medir na parte 4:** o plano calcula três simulações em sequência. Na prova, só o plano de cada fixação levou de 0,7 a 2 s. Tem de rodar fora da tela e não pode travá-la. Mudar uma escolha na fixação 1 refaz as seguintes.

## Pronto quando (o Igor no .exe, com a F3)
PR 1:
1. Bruto com 2 mm em cima: "Faceamento" é o primeiro cartão, e nenhuma operação desce a prumo.
2. Fixação 2, virada: só o faceamento, o Rebaixo Ø16 nº 1 e o que faltar do contorno entram no plano.
3. Os dois cartões dos furos Ø8 dizem de qual rebaixo é cada furo.

PR 2:
1. "Peça inteira" mostra as três fixações da imagem 2, com os dois furos inclinados fora e o motivo.
2. Com pega de 8 e folga de 1, o contorno para em Z-23 e termina na fixação 2. Com pega de 10, para em Z-21.
3. Aplicar cria as três. Depois de confirmar as posições e os zeros, o Gerar faz um programa com dois M00, sem aviso grave.
4. A simulação no Code termina com a peça pronta, menos os dois furos inclinados e o chanfro.

Nos dois: "Só esta fixação" sem sobra em cima dá o mesmo plano de hoje, e os 8 G-codes de referência não mudam.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F3 no fim de cada PR; fotos só com ela.
- Cada PR atualiza o PLANO-MESTRE, a ARQUITETURA, `docs/produtos/assist.md` e a lista de defeitos (C9 e N23 no primeiro).
- Os testes com STEP (`CncStudio.Step.Tests`) rodam à mão.
- Volta em `docs/tarefas/PECA-INTEIRA-01A-volta.md`, `01B` e `01C`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
