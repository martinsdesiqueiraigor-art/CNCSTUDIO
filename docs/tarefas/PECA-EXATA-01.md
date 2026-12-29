# Ficha PECA-EXATA-01: superfície exata + malha num modelo só da peça
Tamanho: G, em três etapas; só a Etapa 2 tem PR · Modelo: Opus 5.6 no plano e onde a tabela diz; Sonnet 5.6 no resto
Base: origin/dev em 7537978. A Etapa 2 só começa depois que a correção da 2ª fixação e dos zeros do Siemens entrar no `dev`; conferir o commit de novo.
Ramos: `local-PECA-EXATA-01A` e `local-PECA-EXATA-01C` (só no PC, nunca no GitHub) e `ajuste-PECA-EXATA-01B` (fluxo normal) · Pasta: C:\Projetos\_worktrees\<ID>
Objetivo: CAM e Assist lerem a mesma peça, com a face exata do STEP ligada à malha e um reconhecimento só.
Ler: `docs/auditoria-engenharia-casillas/CAM/12-arquitetura-alvo.md`, `docs/tarefas/STEP-PONTE-01-volta.md` e `docs/auditoria-engenharia-casillas/ASSIST/reconhecimento-geometrico.md`

**Situação em 29/12:** Etapa 1 liberada, no PC. Etapa 2 aguarda a correção do Siemens e o OK do Igor para os 3 testes. Etapa 3 depende do resultado da Etapa 1. Substitui a ficha ASSIST-BREP-01.

## Decisões já tomadas
- Implantar superfície exata + malha, na direção do desenho TO-BE da auditoria (Igor, 29/12).
- A ponte fica num ramo local no PC e não vai para o GitHub (Igor, 29/12), até ele dizer outra coisa.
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

## Etapa 1: medir a ligação (01A, ramo local, M)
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

## Etapa 2: modelo da peça e reconhecimento único (01B, PR no GitHub, G)
Não usa a ponte nem depende da licença, e nada do ramo local entra neste PR. **Aqui entra a antiga Parte A.** Feita antes, dentro do Assist, ela seria refeita agora; feita aqui, sai uma vez e serve aos dois.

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

## Etapa 3: superfície exata no programa (01C, ramo local, G)
Só se a Etapa 1 passar. O ramo local recebe o `dev` já com a Etapa 2.

| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| 1. Ponte num `.exe` montado no PC | O STEP abre com as faces exatas, sem travar a tela | Opus 5.6 |
| 2. Furo descrito inteiro | Escareado e fundo de broca com medida, no CAM e no Assist | Sonnet 5.6 |
| 3. Raios internos e paredes | Menor raio de canto e de fundo de cada bolsão, a maior fresa que cabe, e aviso de parede inclinada | Opus 5.6 |
| 4. Fechamento | F1 e um STEP real de cliente, com o tempo medido | Sonnet 5.6 |

- Escareado, raio de fundo e parede inclinada só são reconhecidos e avisados. Nenhuma operação 3D é criada aqui.
- **Não promete medida melhor de furo:** os 10 da F1 já saem com o diâmetro certo pela malha.
- STEP que grava cilindro como superfície livre: nessa face vale o que a malha mostra.
- A fatia 1 fixa a versão do Visual C++ e cita a ponte no aviso de terceiros. Nenhum workflow muda.
- O `.exe` com a ponte é só para teste do Igor: não vai para cliente nem para o site.

Pronto quando (o Igor no .exe):
1. F1: esfera R16,25 e filete R3 aparecem separados.
2. Peça com escareado: o aviso diz diâmetro e ângulo, em vez de "superfície curva".
3. Bolsão com raio no fundo: aparece o raio e a maior esférica que cabe.
4. Sem a DLL da ponte, tudo funciona como na Etapa 2.

Pode mexer: `src/CncStudio.Step.Native`, `src/CncStudio.Step`, o modelo da peça e o reconhecimento da Etapa 2, e avisos de terceiros.
Testes autorizados a mudar: nenhum previsto.

## Ramo local: como funciona (Etapas 1 e 3)
Exceção do Igor às regras de push e PR do `CLAUDE.md`. Vale para tudo o que usa a ponte: código, DLL, `.exe`, testes e relatório.

- **Nada sai do PC:** sem push, PR, Prévia, anexo ou cópia do código na pasta do projeto na nuvem. No chat vai só o resultado em texto.
- **Trava no Git do PC:** um `pre-push` que recusa ramo `local-*`. Conferir antes do primeiro commit que ele recusa mesmo. Se já houver outro `pre-push`, juntar, não trocar.
- **Sem o GitHub, quem confere é o PC.** Compilar a DLL, a suíte do Core, o teste mestre e o `CncStudio.Step.Tests` com `PONTE_OBRIGATORIA=1`, para nenhum teste da ponte ser pulado calado.
- **Compilar a DLL** pede o CMake e o Visual C++ no PC, além do pacote do OpenCASCADE com a versão e o hash que estão no `ponte-step.yml`. Se faltar algo, dizer o que é e esperar o OK antes de instalar.
- **A Etapa 1 pode não precisar compilar:** a DLL do teste de 28/12 já entrega as faces e os triângulos. Ela vai dentro do `ponte-teste.exe`, que o Windows desempacota numa pasta temporária ao abrir. O download no GitHub vence em 03/01.
- **Cópia de segurança:** o ramo só existe nesse PC. No fim de cada fatia, `git bundle create` do ramo, conferido com `git bundle verify`, em `C:\Projetos\_backup-local`. Essa pasta não protege se o disco falhar: o Igor escolhe um pendrive ou outro disco para a segunda cópia.
- **Não apagar** a pasta de trabalho nem o ramo local sem ordem do Igor.
- **O `dev` anda, o ramo local fica para trás:** juntar o `dev` nele no começo de cada etapa.

**O que já é público:** o teste da ponte (PR 395) está no `dev`, com o código em C++, o leitor `StepFaceReader` e o `ponte-teste.exe` para baixar até 03/01. Ele não está na `main` nem no instalador. Manter as próximas etapas no PC não desfaz isso, e apagar agora ainda deixaria o código no histórico.

## Licença do OpenCASCADE
A regra do plano mestre continua igual: parecer antes de levar as faces exatas ao produto. As Etapas 1 e 3 são desenvolvimento no PC, e a Etapa 3 só chega ao `dev` com ordem do Igor. Isto não é conclusão jurídica.

**Perguntas ao advogado:**
1. A liberação de 05/11 cobre também código nosso ligado direto ao OpenCASCADE (LGPL 2.1 com exceção)?
2. A ponte pode ir dentro do `.exe` único, como as outras DLLs?
3. A origem pouco clara do pacote OcctNet.Wrapper (defeito D12) impede algo?
4. O teste da ponte que já está público no GitHub, com o `.exe` para baixar, exige alguma providência?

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
- Parar em commit limpo se bater o limite de uso ou algo não fechar; dizer na Volta onde parou e, na Etapa 2, abrir o PR rascunho.
- `dev` não muda sem ordem do Igor: sem merge, sem tag, sem rodar workflow à mão. PR rascunho só na Etapa 2.
- Tela mínima 1280×720. Usa os cartões e avisos que já existem; se precisar de tela nova, imagem aprovada antes. Peça-teste F1 no fim das Etapas 2 e 3.
- O PR da Etapa 2 atualiza o PLANO-MESTRE, a ARQUITETURA e a lista de defeitos (C7, C8 e C13). As etapas locais não mudam documento público.
- Volta em `docs/tarefas/PECA-EXATA-01A-volta.md`, `01B` e `01C` (a 01A e a 01C ficam no ramo local): por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
