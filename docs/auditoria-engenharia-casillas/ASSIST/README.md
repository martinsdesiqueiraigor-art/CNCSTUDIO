# Assist: índice e estado das funções

> **Foto de 27/12/2026.** Parte dos defeitos citados aqui já foi corrigida: ver a [situação de cada um](../CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026).

Commit auditado: 0d5765b

O Assist lê a peça aberta no CAM, sugere operações de fresa ou torno, pede a revisão do usuário e entrega as operações ao CAM. Ele não gera G-code: quem gera é o CAM. Existe só no programa de computador; não achamos a tela dele no `src/CncStudio.Web`.

**Ele usa regras fixas, não IA.** A prova está em [planejamento-operacoes.md](planejamento-operacoes.md#regras-heurística-ou-ia).

## Documentos

| Documento | Assunto |
|---|---|
| [arquitetura-assist.md](arquitetura-assist.md) | Componentes, telas e dados |
| [reconhecimento-geometrico.md](reconhecimento-geometrico.md) | Como a peça STEP, DXF ou de torno vira furos, bolsões e contornos |
| [planejamento-operacoes.md](planejamento-operacoes.md) | Estratégia, ferramenta, parâmetros, ordem, revisão e orçamento |
| [integracao-cam.md](integracao-cam.md) | O que entra no CAM, o que se perde e o que falta preencher |

Ver também [INTEGRATION](../INTEGRATION/README.md), [CAM](../CAM/README.md) e [CODE](../CODE/README.md).

## Estado das funções

Base dos testes: a suíte do Core rodou nesta auditoria com 3573 testes aprovados, 2 pulados e nenhuma falha. A suíte de STEP teve 9 aprovados. A suíte da tela (App) **abortou sem executar nenhum teste**, então nada de tela é dado como validado. Nada foi validado em máquina real.

| Função | Classificação | Prova ou limite |
|---|---|---|
| Ler contornos, furos e bolsões do STEP | Parcial | `StepPlanSourceTests.Peca_com_bolsao_e_ilha_vira_contornos_com_profundidade_real` confere contornos e profundidade. Falha em furo aberto por baixo (achado C3) e em rebaixo concêntrico (C7) |
| Conferir o desenho DXF antes de planejar | Validada | `ContourAuditTests`, 12 testes |
| Furo com broca do mesmo diâmetro | Parcial | `PlanDrillThroughTests.Passante_desce_a_ponta_e_a_saida_digitada`. Não vale para os casos C3 e C7 |
| Furo grande com broca e fresa | Parcial | `AssistFresa02Tests.Degrau_sai_com_a_fresa_de_50_e_o_furo_com_broca_e_interpolacao` cobre furo passante. Em furo cego há o problema C4 |
| Bolsão, com ilhas e com uma ou duas fresas | Validada | `StepPlanSourceTests.O_plano_do_STEP_faz_bolsao_com_ilha_na_profundidade_do_modelo_e_gera_o_G_code`; `PlanPocketTests`, 5 testes |
| Degrau aberto | Validada | `AssistFresa02Tests` simula e mede a altura do material após o degrau |
| Contorno da peça | Validada | `AssistPlannerTests.O_plano_vira_programa_que_o_cam_gera_nos_dois_comandos` confere que o CAM gera em Fanuc e Siemens |
| Faceamento, chanfro, rosca, alargar, mandrilhar | Ausente | Não há criação dessas operações em `src/CncStudio.Core/Assist/Planner.cs` |
| Acabamento separado de parede ou fundo | Ausente | Idem |
| Operações 3D, 3+2, 4º eixo, segunda fixação | Ausente | Idem |
| Plano de torno por fora, furo, interno, canal de face e corte | Validada | `LathePlannerTests.T1_gera_o_programa_e_simula_sem_aviso`: uma peça de referência |
| Torno: rosca, canal externo, alívio e tubo | Ausente | `LathePlanShapeTests.Tubo_fica_fora`; nota fixa em `src/CncStudio.Core/Assist/LathePlanShape.cs:50` |
| Revisão obrigatória e recusa de plano desatualizado | Validada | `PlanReviewTests` (34) e `PlanStampTests` (71) |
| Conferência da morsa | Parcial | `ViseCheckTests` cobre contorno. Erra no degrau aberto (C5) |
| Alturas Z com zero na base | Parcial | Calcula certo se o usuário digitar pelo topo da peça; o texto da tela induz ao erro (C6) |
| Dados iniciais de corte | Não validada | Todos os materiais de partida são marcados como rascunho (`src/CncStudio.Core/Assist/AssistLibrary.cs:195-222`) |
| Orçamento | Validada (conta) | `QuoteTests` (10) e `QuoteProgramTests` (3). O tempo é estimativa |
| `FacePocket`, `CamJobPart.AddPocket` e `CamJobPart.AddDrilling` | Legada | Busca por chamadas: só testes usam; no produto há só citações em comentário (`src/CncStudio.Core/Cam3D/FaceMenu.cs:31`, `:197`) |

"Validada" quer dizer que o caso coberto pelo teste passou, não que toda peça funciona.

## Achados citados nestes documentos

| Id | Gravidade | Resumo |
|---|---|---|
| C1 | Crítica | O simulador não acusa o primeiro rápido do programa dentro do material |
| C2 | Crítica | Furação criada no CAM usa o topo do furo e pode aproximar dentro da peça |
| C3 | Crítica | O Assist fura por cima um furo que só abre por baixo |
| C4 | Alta | Depois do pré-furo, a fresa mergulha em material que sobrou |
| C5 | Alta | A conferência da morsa aprova degrau que entra no mordente |
| C6 | Média | Alturas Z erradas quando o zero fica na base e o usuário segue o texto da tela |
| C7 | Média | Rebaixo concêntrico vira duas furações |
| C8 | Média | Reconhecimento repetido, com regras diferentes |
| C9 | Média | Bruto mais alto que a peça sem faceamento |
| C10 | Média | Um só limite de rotação para fresa e torno (suspeita) |
| C11 | Baixa | Placa do torno com medidas supostas |
| C12 | Baixa | Mesmo T com dois diâmetros: o Code usa o primeiro |
| C13 | Baixa | `docs/produtos/assist.md` difere do código |

## Questões pendentes

- Comportamento das telas: os testes de App não rodaram.
- Dados de corte nunca comparados com catálogo nesta auditoria.
