# 09 · Ferramentas, encadeamento, validação e pós

Commit auditado: 0d5765b

Relacionados: [catálogo](02-catalogo-estrategias.md) · [fundamentos](04-fundamentos-matematicos.md). Simulação e estoque: [06](06-simulacao-virtual.md) e [05](05-estoque-evolutivo.md).

```mermaid
flowchart TD
  A["Trabalho: peça, bruto, zero, operações"] --> B["CamJobBuilder: gera cada operação"]
  B --> C{"Precisa do estoque anterior?"}
  C -- "resto ou começar no material" --> D["CamStockTimeline: simula em ordem e recalcula"]
  C -- "não" --> E["Assemble: junta"]
  D --> E
  E --> F{"Tem erro?"}
  F -- "sim" --> G["Programa vazio"]
  F -- "não" --> H["CamPost: Fanuc ou Siemens"]
  H --> I["Simulação e avisos: só informam"]
```

## Ferramentas: banco, F e T

- **F** = número da ferramenta no banco. **T** = posição no magazine ou na torre, escolhida em cada trabalho.
- O trabalho guarda **cópia** dos dados (`ToolBankPick.Apply`, `src/CncStudio.Core/Cam/ToolBankPick.cs:240`; torno em `:136`). Mudar o banco depois não muda o trabalho; se Ø ou nome divergirem, avisa (`Conflict`, `:492`).
- Toda operação precisa vir do banco ativo: `OutsideCabinet` (`:331`) na fresa e `LatheOutsideBank` (`:421`) no torno. **Esse bloqueio está na tela** (`src/CncStudio.App/Modules/JobView.axaml.cs:967`, `src/CncStudio.App/Modules/LatheJobView.axaml.cs:205`), não em `CamJobBuilder.Build`. Quem chama o Core direto gera sem banco; esta auditoria fez isso.
- Dois F no mesmo T: não gera (`src/CncStudio.Core/Cam/CamJob.cs:492-497`; torno `src/CncStudio.Core/Cam/LatheJob.cs:467-470`). Teste `BancoT01Tests.Mesma_ferramenta_em_dois_T_gera_e_duas_no_mesmo_T_nao`.
- Só cadastro: broca de centro, alargador e mandrilhadora não têm forma no simulador (`src/CncStudio.Core/Cam/ToolBank.cs:13-14`).

## Sequência

A ordem é a da árvore. **Não há ordenação automática** por ferramenta, nem aviso de "fure antes" além do pré-furo. No torno, o sangramento é sempre o último (`src/CncStudio.Core/Cam/LatheJob.cs:382-394`).

Regras entre operações:

| Situação | O que o código faz | Onde |
|---|---|---|
| Mesma ferramenta em sequência | Não troca; só muda o S (fresa) | `src/CncStudio.Core/Cam/CamPost.cs:269-313` |
| Mesma ferramenta no torno com Vc diferente | **Não reescreve a velocidade** (achado A4) | `src/CncStudio.Core/Cam/LathePost.cs:132,159` |
| Face girada e depois operação plana | Volta o eixo a 0° | `src/CncStudio.Core/Cam/CamPost.cs:457-478` |
| Eixo que não pode voltar a 0° | Não gera | `src/CncStudio.Core/Cam/CamJob.cs:528-533` |
| Fim do programa com eixo girado | Sobe à referência e volta a 0° | `RotaryZeroAtEndTests` |
| Primeira operação plana em programa com eixo A | **Não escreve A0** (achado A11) | mesmo trecho |
| Troca de Z seguro entre operações, mesma ferramenta | Movimento diagonal (achado A12) | `src/CncStudio.Core/Cam/CamPost.cs:377` |

**Rápidos.** `CamRapids.Straighten` separa subida e deslocamento **dentro** de cada operação (`src/CncStudio.Core/Cam/CamJob.cs:636-639`; teste `CamRapidos02Tests.Regra_sobe_antes_de_andar_e_anda_antes_de_descer`). A ligação **entre** operações fica com o pós e não passa por essa regra.

Saída real da sonda, segunda operação com Z seguro 40:

```
Z5.
(ALTO)
X92. Y7. Z40.
```

Na furação com a mesma ferramenta, o XY anda antes de subir:

```
Z5.
(FURO ALTO)
G0 X110. Y10.
G43 H1 Z40.
```

## Validação

### O que trava a geração

| Fresa | Onde |
|---|---|
| Campo vazio ou inválido na operação | `CamJobInfo.MissingError`, `src/CncStudio.Core/Cam/CamJobInfo.cs:337` |
| Erro do gerador (não cabe, parâmetro inválido) | `Assemble`, `src/CncStudio.Core/Cam/CamJob.cs:502` |
| Dois F no mesmo T | `:503` |
| Programa nº, G5x, zero da peça | `:516-525` |
| Eixo que não volta a zero | `:528-533` |
| Peça ausente, bruto ausente ou incompleto, rotação acima do fuso | `CamJobInfo.Pending` e `Blocks`, `src/CncStudio.Core/Cam/CamJobInfo.cs:77-139` (tela) |
| Ferramenta fora do banco | tela |
| Passe do adaptativo maior que o comprimento de corte | `CamJobInfo.AdaptiveDepth`, `:255`; tela (`src/CncStudio.App/Modules/JobView.axaml.cs:964,1063`) |
| Macho e mandrilhar no Siemens | `src/CncStudio.Core/Cam/CamJob.cs:364-366` |

| Torno | Onde |
|---|---|
| Campo vazio, erro do gerador, dois F no mesmo T | `src/CncStudio.Core/Cam/LatheJob.cs:423-430` |
| Ponto seguro dentro da barra | `LatheSafePoint.Problem`, `:563-599`; `TornoRapido01Tests` |
| Bruto menor que a peça | `StockTooSmall`, `:424` |
| Operação depois do sangramento | `:391-393` |
| Sangramento acima do fuso | `:395-398` |
| Ferramenta fora do banco | tela |

### O que só avisa

O código diz isso: "Grave: o CAM calculou que bate, quebra ou corta errado. **Só avisa: não trava nada que já não travasse**" (`src/CncStudio.Core/Cam/CamWarnings.cs:11`). No torno: "Nenhum trava Gerar" (`src/CncStudio.Core/Cam/LatheJobValidation.cs:9`).

Só avisam, mesmo quando achados:
- rápido dentro do material (e o Validar pode não achar o primeiro rápido depois da troca: ver [simulação virtual](06-simulacao-virtual.md), achado B1);
- corte além da peça;
- porta-ferramenta batendo;
- passe em Z maior que o comprimento de corte, fora do adaptativo (`src/CncStudio.Core/Cam/CamWarnings.cs:419`);
- no torno, corte dentro da castanha, suporte batendo e aresta de trás cortando (`src/CncStudio.Core/Cam/LatheJobValidation.cs:80-83,219-222`).

### O que ninguém confere
- Arco de entrada do contorno contra a parede oposta (A2).
- Ø e profundidade do pré-furo (A6).
- Avanço do macho contra o passo.
- Altura de giro contra a quina da peça (A5).
- Sem peça 3D (trabalho só com DXF), não há comparação de corte além da peça: `CamStockCompare.Create` precisa da malha (`src/CncStudio.Core/Cam/CamStockCompare.cs:165`). Com DXF, os casos A1 e A2 saem **sem aviso do gerador**; só aparecem se o usuário olhar a simulação.
- Rápido dentro do material em face girada ou bruto em voxels: devolve "não conferido" (`src/CncStudio.Core/Cam/CamJobValidation.Simulation.cs:16`).

O aviso "a descida é vertical sobre material já retirado" aparece mesmo quando a descida é no material cheio, e é classificado como lembrete (`src/CncStudio.Core/Cam/CamWarnings.cs:519`). Ver A9.

## Pós-processadores

São dois, escritos em código: não há arquivo de pós editável pelo usuário.

### Fresa (`src/CncStudio.Core/Cam/CamPost.cs`)

| Item | Fanuc | Siemens |
|---|---|---|
| Início | `G21 G17 G40 G49 G80 G90 G94` | `G71 G17 G40 G90 G94` |
| Troca | `G91 G28 Z0`, `T M6` | `G0 G53 Z0`, `T`, `M6` |
| Comprimento | `G43 H` | aresta D |
| Compensação | `G41/G42 D` | `G41/G42` |
| Arco | G2/G3 com I e J | igual |
| Furo | G98 com G81, G82, G83, G73, G84, G85, G86, G89 | `MCALL CYCLE81/82/83` |
| Alta velocidade | Não escreve | Não escreve |
| 3+2 no comando (G68.2, CYCLE800) | Não | Não |

Corretor H e D são sempre iguais ao T na fresa. Três casas decimais. Teste mestre: `CamJobGoldenTests.Fresa_antiga_abre_e_gera_o_mesmo_programa`.

### Torno (`src/CncStudio.Core/Cam/LathePost.cs`)

| Item | Fanuc | Siemens |
|---|---|---|
| Ferramenta | `T0101` | `T1 D1` |
| Vc | `G50 S` e `G96 S M3` | `G96 S M3 LIMS=` |
| Perfil | G71 e G70 (tipo II no rebaixo) | CYCLE95 com contorno rotulado |
| Rosca | G76 em duas linhas | CYCLE97 |
| Canal, furo, face, sangramento | G0 e G1 | G0 e G1 |
| Compensação | G42/G41 só no acabamento | igual |

O sentido do fuso é sempre M3. Não há contraponto, segunda placa, eixo C nem ferramenta acionada. Teste mestre: `CamJobGoldenTests.Torno_antigo_abre_e_gera_o_mesmo_programa`.

**O que o teste mestre prova.** Que o texto do programa não mudou em relação à referência. Não prova que o corte está certo.

## Divergências entre comentário e código

| Texto | Código |
|---|---|
| "Rápido nunca sobe nem desce andando" (`CamRapids`) | Vale só dentro da operação (A12) |
| Bruto: "as operações ainda não o usam" (comentário de `JobStock`, `src/CncStudio.Core/Cam/CamJob.cs`) | Várias já usam: resto, começar no material, desbaste 3D |
| Macho e Mandrilhar "em breve" (`src/CncStudio.Core/Cam/CamPalette.cs:81-82`) | Já existem no ciclo da Furação |
| Texto no cilindro: "zero de Z é o centro do eixo menos o raio" (`src/CncStudio.Core/Cam/RotaryWrap.cs:109`) | Superfície em `Zpivô + raio` (`:48`) (A10) |

## Ideias para o TO-BE
- Travar, com liberação consciente, o que é "Grave".
- Passar a ligação entre operações pela mesma regra dos rápidos.
- Levar o bloqueio do banco para o Core.
- Conferir o corte contra o contorno também sem peça 3D.
- Pós por arquivo de configuração.

## Questões pendentes
- Siemens: `G0 G53 Z0` sai com a aresta D ainda ativa (`src/CncStudio.Core/Cam/CamPost.cs:246,292`). Se o comprimento entra na conta depende da configuração da máquina. Não dá para confirmar sem um comando real.
- Pivôs do perfil "em coordenadas da máquina" e programa em G54: a relação entre os dois não foi provada aqui; ver a simulação.
- Não foi verificado se a lista de avisos da simulação mostra a volta inteira do A1 com esse nome.
