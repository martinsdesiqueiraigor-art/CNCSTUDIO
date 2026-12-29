# Ficha PECA-EXATA-01: superfície exata + malha num modelo só da peça
Tamanho: G, em três etapas com PR próprio · Modelo: Opus 5.6 no plano e onde a tabela diz; Sonnet 5.6 no resto
Base: origin/dev em 7537978. A Etapa 2 só começa depois que a correção da 2ª fixação e dos zeros do Siemens entrar no `dev`; conferir o commit de novo.
Ramos: ajuste-PECA-EXATA-01A, 01B e 01C · Pasta: C:\Projetos\_worktrees\<ID>
Objetivo: CAM e Assist lerem a mesma peça, com a face exata do STEP ligada à malha e um reconhecimento só.
Ler: `docs/auditoria-engenharia-casillas/CAM/12-arquitetura-alvo.md`, `docs/tarefas/STEP-PONTE-01-volta.md` e `docs/auditoria-engenharia-casillas/ASSIST/reconhecimento-geometrico.md`

**Situação: aguarda o OK do Igor. Nenhum código foi escrito.** Substitui a ficha ASSIST-BREP-01.

## Decisões já tomadas
- Implantar superfície exata + malha, na direção do desenho TO-BE da auditoria (Igor, 29/12).
- A arquitetura alvo é direção, não ordem de reescrever (28/12). Por isso o cálculo dos percursos não muda aqui.

## Como fica
```mermaid
flowchart LR
  STEP["STEP"] --> MALHA["Malha de hoje"]
  STEP --> EXATA["Faces exatas (ponte)"]
  STL["STL"] --> MALHA
  MALHA --> PECA["Modelo da peça"]
  EXATA -. "quando houver" .-> PECA
  PECA --> REC["Reconhecimento único"]
  REC --> AS["Assist"]
  REC --> CAM["CAM"]
```

- **Modelo da peça (Core):** as regiões da malha de hoje e, quando houver, as faces exatas ligadas a cada uma: tipo, raio, eixo. O Core não conhece o OpenCASCADE; quem preenche é o `CncStudio.Step`.
- **A malha de hoje continua sendo a base.** As operações salvas acham a face por ela. Nada novo vai para o `.casillas-job`, e a malha da peça inteira não fica mais fina, porque isso quebra essas referências.
- **Reconhecimento único:** diz furo, rebaixo, bolsão, degrau, por onde abre e o que não dá para usinar. Hoje o CAM e o Assist têm regras separadas (defeito C8), e por isso o CAM usina bolsão aberto de um lado e o Assist o ignora.
- **Sem ponte, sem STEP ou com erro na leitura:** o mesmo reconhecimento roda só com a malha. DXF segue como hoje. Nunca trava.

## Etapa 1: medir a ligação (PR 01A, M)
É o maior risco, e ainda não foi medido. Nada muda no programa; pode começar já, porque não toca no CAM.

| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| 1. Ligar cada triângulo da malha de hoje à face exata do mesmo lugar e direção, e medir | Um relatório que diz se dá para seguir | Opus 5.6 |

**Peças:** F1 em STEP, na posição normal e virada de lado; e a peça livre (`peca-livre.step`). A F2 usa o mesmo STL da F1, na mesma posição, e não tem STEP: a medida da F1 vale para ela.

**Dá para seguir se, nos três casos:**
1. Todo triângulo tem uma face, e os vértices dele ficam a até 0,001 mm dela. Em superfície livre, a conferência é pela malha da própria ponte.
2. Na F1, a calota aparece como esfera R16,25 e filete R3, e os 10 furos caem nos cilindros certos, também com a peça virada.
3. As faces guardadas nas operações continuam sendo achadas.
4. A ligação e a leitura somam até 0,5 s na F1, sem contar a primeira carga.

**Se falhar:** a superfície exata para aqui. A Etapa 2 continua valendo, porque funciona só com a malha.

Pode mexer: `src/CncStudio.Step`, `tests/CncStudio.Step.Tests` e uma classe nova no Core, que nenhuma tela usa ainda.

## Etapa 2: modelo da peça e reconhecimento único (PR 01B, G)
Não depende da ponte nem da licença. **Aqui entra a antiga Parte A.** Feita antes, dentro do Assist, ela seria refeita agora; feita aqui, sai uma vez e serve aos dois.

| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| 1. Modelo da peça | Nada na tela; CAM e Assist passam a receber a mesma peça | Opus 5.6 |
| 2. Furos por uma regra só | Rebaixo reconhecido igual nos dois. No Assist, broca no furo e fresa no rebaixo, com fundo plano (C7). Furo inclinado mais de 0,5° deixa de passar por reto | Opus 5.6 |
| 3. Bolsões e degraus por uma regra só | O Assist passa a sugerir bolsão e degrau abertos de um lado, pela conta que o CAM já tem | Opus 5.6 |
| 4. Fechamento | F1 gerada e simulada; `docs/produtos/assist.md` corrigido (C13) | Sonnet 5.6 |

- Hoje um furo com até uns 8° de inclinação passa por vertical. Isso foi lido no código, não rodado.
- Se outra parte da peça estiver no caminho da saída do bolsão, a operação fica fora, com aviso.
- No CAM, criar operação à mão continua igual. Muda só o texto dos furos e a recusa do furo inclinado.

Pode mexer: `src/CncStudio.Core/Assist/`, `src/CncStudio.Core/Cam3D/`, `JobFromGeometry.cs`, `PocketLoopReport.cs` e quem lê a peça em `JobView`.
Não pode mexer: percursos, fixações, zeros, pós, Code, torno, formato do `.casillas-job`, workflows.

**Testes autorizados a mudar** (com o OK desta ficha), todos em `AssistStepF1Tests.cs`:
- `Bolsao_aberto_fica_fora_com_aviso`: passa a esperar o bolsão no plano.
- `Plano_da_F1_usa_as_ferramentas_do_armario_na_ordem_certa` e `Aplicado_no_CAM_gera_sem_erro_e_deixa_o_bolsao_no_fundo_do_modelo`: ganham a operação nova, e a ordem anda.

Pronto quando (o Igor no .exe):
1. F1 em STEP: o bolsão aberto aparece em Sugerir, e o programa gera e simula sem rápido no material.
2. Furo Ø8 com rebaixo Ø16 × 5: CAM e Assist dizem a mesma coisa, e o Assist deixa o fundo plano na simulação.
3. Furo a 5°: nem o CAM nem o Assist sugerem furação, e o aviso diz o Ø e o ângulo.
4. DXF, STL e os 8 G-codes de referência saem iguais aos de antes.

## Etapa 3: superfície exata no programa (PR 01C, G)
Só se a Etapa 1 passar.

| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| 1. Ponte no `.exe` de teste | O STEP abre com as faces exatas, sem travar a tela | Opus 5.6 |
| 2. Furo descrito inteiro | Escareado e fundo de broca com medida, no CAM e no Assist | Sonnet 5.6 |
| 3. Raios internos e paredes | Menor raio de canto e de fundo de cada bolsão, a maior fresa que cabe, e aviso de parede inclinada | Opus 5.6 |
| 4. Fechamento | F1 e um STEP real de cliente, com o tempo medido | Sonnet 5.6 |

- Escareado, raio de fundo e parede inclinada só são reconhecidos e avisados. Nenhuma operação 3D é criada aqui.
- **Não promete medida melhor de furo:** os 10 da F1 já saem com o diâmetro certo pela malha.
- STEP que grava cilindro como superfície livre: nessa face vale o que a malha mostra.
- A fatia 1 muda o `previa.yml`, que é protegido, fixa a versão do Visual C++ e cita a ponte no aviso de terceiros. A liberação será pedida nessa hora.

Pronto quando (o Igor no .exe):
1. F1: esfera R16,25 e filete R3 aparecem separados.
2. Peça com escareado: o aviso diz diâmetro e ângulo, em vez de "superfície curva".
3. Bolsão com raio no fundo: aparece o raio e a maior esférica que cabe.
4. Sem a DLL da ponte, tudo funciona como na Etapa 2.

Pode mexer: `src/CncStudio.Step.Native`, `src/CncStudio.Step`, o modelo da peça e o reconhecimento da Etapa 2, avisos de terceiros e o workflow liberado.
Testes autorizados a mudar: nenhum previsto.

## Licença do OpenCASCADE: onde fica a trava
As Etapas 1 e 2 não levam nada novo do OpenCASCADE ao produto. A escolha vale para a Etapa 3.

| | Trava antes do produto (regra de hoje) | Trava só na `main` (recomendo) |
|---|---|---|
| Etapa 3 | Só começa com o parecer | Desenvolve e testa no `dev` |
| `main` | Sem mudança | A DLL da ponte **não entra** no instalador até o parecer. O resto publica normalmente, porque sem a DLL o programa usa a malha |
| Risco | Atrasa | Se o parecer for contra, a Etapa 3 é perdida. E o `.exe` de teste do `dev` fica 3 dias no GitHub, que é público |

A segunda opção **muda a regra do plano mestre**, então só vale com o sim do Igor. Isto não é conclusão jurídica.

**Perguntas ao advogado:**
1. A liberação de 05/11 cobre também código nosso ligado direto ao OpenCASCADE (LGPL 2.1 com exceção)?
2. A ponte pode ir dentro do `.exe` único, como as outras DLLs?
3. A origem pouco clara do pacote OcctNet.Wrapper (defeito D12) impede algo?
4. Um `.exe` de teste baixável no GitHub já conta como distribuição?

## Próximos passos, cada um com ficha própria
1. **Não repetir na 2ª fixação o que já foi usinado: antes da Etapa 2.** É pequeno, usa a sobra que o CAM já calcula e evita programa errado.
2. **Plano 3D simples (desbaste, resto e acabamento): depois da Etapa 2.** Não precisa das faces exatas.
3. **Sugerir as fixações: depois da Etapa 2.** Precisa do lado por onde cada forma abre, que o reconhecimento único passa a dizer.
4. **Percurso e validador usando a face exata: depois da Etapa 3.** É o resto do desenho TO-BE.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Nas Etapas 1 e 3, rodar à mão `tests/CncStudio.Step.Tests`, que fica fora do CI.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Usa os cartões e avisos que já existem; se precisar de tela nova, imagem aprovada antes. Peça-teste F1 no fim das Etapas 2 e 3.
- Cada PR atualiza o PLANO-MESTRE, a ARQUITETURA e a lista de defeitos (C7, C8 e C13 na Etapa 2).
- Volta em `docs/tarefas/PECA-EXATA-01A-volta.md`, `01B` e `01C`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
