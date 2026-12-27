# Integração do Assist com o CAM

Commit auditado: 0d5765b

## Como as operações entram

O Assist entrega objetos `CamOperationSpec`, o mesmo tipo que a tela do CAM edita. Não há arquivo nem conversão de formato no meio.

| Passo | O que acontece | Evidência |
|---|---|---|
| 1 | Confere de novo se o plano vale e refaz a revisão | `src/CncStudio.App/Modules/AssistView.Plan.cs:129-150` |
| 2 | Grava um banco só com as ferramentas da peça e o deixa ativo | `src/CncStudio.App/MainWindow.Modules.cs:256-268` |
| 3 | Preenche a fixação, só se estiver vazia | `SetJobFixtureIfEmpty`, ligado no mesmo arquivo |
| 4 | Preenche material, altura da peça e parte do bruto | `CamJobStock.FillFromPlan`, `src/CncStudio.Core/Cam/JobStockShape.cs:593-609` |
| 5a | STEP: acrescenta contornos no fim da lista e corrige os índices das operações | `src/CncStudio.App/Modules/JobView.Geometry.cs:49` |
| 5b | DXF: usa os contornos que o trabalho já tem | `src/CncStudio.App/Modules/JobView.axaml.cs:350`, `:371` |
| 6 | Torno: **substitui** as operações do trabalho | `src/CncStudio.App/Modules/AssistView.Lathe.cs:448` |

Na fresa, aplicar **acrescenta**. Aplicar dois planos soma as operações dos dois. No torno, troca tudo.

Provas: `AssistPlannerTests.O_plano_vira_programa_que_o_cam_gera_nos_dois_comandos`, `AssistStepF1Tests.Aplicado_no_CAM_gera_sem_erro_e_deixa_o_bolsao_no_fundo_do_modelo` e `AssistStepF1Tests.Operacao_deslocada_leva_junto_os_contornos_da_geometria`. Todas testam o Core, não os botões.

## O que passa, muda ou se perde

| Dado do Assist | No CAM | Situação |
|---|---|---|
| Tipo de operação, contorno, ferramenta F e T, rotação, avanços | Iguais | Compartilhado |
| Profundidade | Vira Z do fundo: topo − profundidade | Convertido |
| Entrada, passo, sobremetal, bicada, saída do furo | Iguais | Compartilhado |
| Origem dos valores (Assist, rascunho, digitado) | Marca `OpOrigin` na operação | Compartilhado (`src/CncStudio.Core/Assist/PlanReview.cs:369`) |
| Morsa escolhida | Tipo e descrição em texto | **Perda:** abertura, mordente e altura não vão como números (`src/CncStudio.Core/Assist/ViseCheck.cs`, `Fixture`) |
| Material | Só o nome | **Perda:** dados de corte ficam na biblioteca |
| Notas do plano e partes deixadas fora | Mensagem na tela; o aviso do orçamento vale só na sessão | **Perda** ao fechar |
| Decisão sobre a peça solta | Muda ou não a lista de operações | **Perda:** a escolha não fica no trabalho |
| Ligação da operação com a face do STEP | Mantida nos bolsões que têm origem na face | Parcial |

## O que o usuário ainda preenche

| Campo | Por quê |
|---|---|
| Sobras do bruto em X e Y | `FillFromPlan` deixa vazias. `AssistFresa02Tests.Material_e_espessura_do_Assist_entram_no_trabalho_sem_trocar_o_bruto_definido` confere |
| Zero da peça | Não vem do plano |
| Número do programa e G54 a G59 | Não vêm do plano |
| Perfil da máquina | Sem ele, a rotação fica sem conferência |
| Fixação, se não escolheu morsa | Só vira aviso |
| Operações que o Assist não faz | Faceamento, chanfro, rosca, acabamento, 3D |

Zero, número e bruto exigidos travam a geração do programa, e o CAM diz o que falta (`src/CncStudio.Core/Cam/CamJob.cs`, `CamJobBuilder.Assemble`). Nada é suposto nesse ponto.

## Referência de altura

O CAM mede todo Z a partir do **topo da peça pronta** e só desloca para o zero escolhido na saída (`src/CncStudio.Core/Cam/JobZero.cs:27-32`). O texto do Assist fala em "coordenada do seu zero-peça".

| Zero na base, peça de 20 mm | Topo digitado | Saída do furo passante |
|---|---|---|
| Como o texto sugere | 20 | `Z15.996 R42.`: quase tudo no ar |
| Como o CAM espera | 0 | `Z-4.004 R22.`: correto |

Rodado em `provas/C2` (achado C6).

## Depois de aplicado

- Mudar o desenho não refaz o plano. É preciso sugerir de novo.
- Editar a operação no CAM não volta ao Assist.
- O orçamento é avisado quando o programa do trabalho muda (`Cam.JobProgramChanged`, `src/CncStudio.App/MainWindow.Modules.cs:294`).

## Ideia para o TO-BE

- Preencher o topo com 0 e explicar que ele é medido da peça pronta.
- Guardar no trabalho as partes deixadas fora e a decisão de fixação.
- Levar a morsa como medidas, para o Code e o CAM desenharem e conferirem.

## Questões pendentes

- O fluxo completo pela tela não foi exercitado: a suíte de App abortou.
- Aplicar o plano duas vezes: o acréscimo foi lido no código, não rodado.
