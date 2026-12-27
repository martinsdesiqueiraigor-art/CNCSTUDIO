# Planejamento de operações

Commit auditado: 0d5765b

## Regras, heurística ou IA?

**São regras e heurísticas fixas em C#. Não há IA.**

- `AssistPlanner.PlanCore` (`src/CncStudio.Core/Assist/Planner.cs:143`) e `LathePlanner.Plan` (`src/CncStudio.Core/Assist/LathePlanner.cs:76`) são sequências de condições, ordenações e contas.
- Busca por `HttpClient`, `Anthropic`, `OpenAI`, `Onnx`, `ML.NET` e `neural` em `src/CncStudio.Core/Assist` e nas telas `Assist*`: nenhum resultado. O único `HttpClient` do programa está na conta do usuário (`src/CncStudio.App/Account/AccountApi.cs:26`).
- O mesmo dado de entrada dá o mesmo plano. `PlanStampTests.Voltar_aos_mesmos_dados_deixa_o_plano_valido_de_novo` confere a marca do plano.

## Fresa: ordem das operações

```mermaid
flowchart LR
  A["Degraus, do raso ao fundo"] --> B["Furos, Ø crescente"] --> C["Bolsões"] --> D["Furos dentro de bolsões"] --> E["Contorno da peça"]
```

O contorno fica por último porque solta a peça (`Planner.cs:783-793`).

## Fresa: regras

| Condição | Decisão | Evidência |
|---|---|---|
| Falta contorno fechado, espessura, material ou ferramenta | Não planeja; diz o motivo | `Planner.cs:159-169` |
| Desenho cruzado ou ambíguo | Não planeja | `Planner.cs:179` |
| Contorno de maior área | É a peça | `Planner.cs:186` |
| Círculo até Ø20 sem ilha | É furo; o resto é bolsão | `Planner.cs:208` |
| Broca com diferença de Ø menor que 0,05 mm e que alcança o fundo | Fura direto | `Planner.cs:358`, `:392` |
| Furo mais fundo que 3 × Ø | Ciclo com bicada, passo igual ao Ø | `Planner.cs:421` |
| Círculo maior que Ø20 | Broca e depois fresa; opção de só fresa | `Planner.cs:575-617`, `:677-686` |
| Broca do furo grande | A maior entre metade do Ø do furo e o Ø do furo menos 1 mm; depois a maior fresa que cabe no Ø da broca | `Planner.cs:580-594` |
| Bolsão | Maior fresa que cabe, até metade do lado menor e no máximo Ø20 | `Planner.cs:630`, `:915` |
| Contorno | Maior fresa até Ø12; sem ela, a menor acima | `Planner.cs:823-845` |
| Corte útil menor que a profundidade | Fresa descartada; no degrau aceita descer em passes | `Planner.cs:224` |
| Profundidade maior que 5 × Ø | Só em último caso, com aviso | `Planner.cs:861-866` |
| Opção escolhida | É testada no gerador do CAM; se falhar, tenta a próxima | `Planner.cs:906` |
| Bolsão no adaptativo | Carga lateral 15% do Ø, entrada em hélice, uma ou duas fresas | `src/CncStudio.Core/Assist/PlanPocket.cs:84-131` |

## Parâmetros

Rotação: `n = Vc × 1000 / (π × D)`, com `n` em rpm, `Vc` em m/min e `D` em mm.

Avanço: `F = n × fz × z`, com `fz` em mm por dente e `z` dentes. O `fz` é limitado a 0,8% do Ø (`src/CncStudio.Core/Assist/AssistLibrary.cs:63-66`).

| Parâmetro | Regra | Evidência |
|---|---|---|
| Avanço em Z da fresa | 40% do avanço em XY | `Planner.cs:289` |
| Passe em Z | Ø × fator do material, até o corte útil | `Planner.cs:339` |
| Passo lateral do bolsão | 60% do Ø; sobremetal 0,1 mm | `Planner.cs:590` |
| Broca | Cadastro; depois material; depois um quarto da conta da fresa, com aviso | `Planner.cs:293-300` |
| Alturas Z | O plano usa 50, 2 e 0 só como sugestão; a revisão exige digitação | `src/CncStudio.Core/Assist/PlanReview.cs:241-255` |

O plano não calcula potência, torque, força, flexão nem vida da ferramenta. As próprias notas dizem "critério só de geometria".

## Biblioteca de material

Oito materiais, três morsas e três castanhas de partida, todos marcados como rascunho (`AssistLibrary.cs:195-222`). O usuário pode editar, importar e exportar em JSON. Os dados de torno nascem vazios e aparecem como falta (`LathePlannerTests.Material_sem_dado_de_torno_aparece_como_falta_e_impede_aplicar`).

## Torno

Ordem: facear, desbaste externo, acabamento externo, furo de centro, furo, interno, canal de face e corte. Referência: `LathePlanShapeTests.T1_da_as_oito_operacoes_na_ordem_de_maquina`.

| Condição | Decisão | Evidência |
|---|---|---|
| Ferramenta inativa ou de mão esquerda | Não entra | `LathePlanner.cs:80` |
| Broca curta ou barra que não cabe | Não entra | `LathePlannerTests.Broca_curta_nao_entra`, `Barra_que_nao_cabe_no_furo_nao_entra` |
| Raio da pastilha maior que o canto | Não serve para acabamento | `LathePlannerTests.Acabamento_nao_usa_raio_maior_que_o_canto_da_peca` |
| Falta dado do material, T ou campo da revisão | Aparece como falta e impede aplicar | `LathePlannerTests` |
| Operação completa | Testada no gerador do torno | `LathePlanner.cs:115` |
| Furo de fundo plano | Avisa que sobra o cone da broca | `LathePlanShapeTests.Furo_de_fundo_plano_avisa_que_sobra_o_cone` |

A fresa não tem o último aviso.

## Revisão e confirmação

O botão Aplicar só libera depois de `PlanReview.Review` (`PlanReview.cs:208`):

1. O plano ainda corresponde ao desenho, material, espessura, ferramentas e fuso.
2. Cada T é válido.
3. A rotação cabe no fuso, **se** o perfil informar o limite. Sem limite, há só uma nota.
4. O usuário escolheu o que fazer com a peça que solta no contorno.
5. As alturas seguem seguro > aproximação > topo.
6. Cada profundidade foi confirmada e cabe no corte da ferramenta. No STEP elas já vêm preenchidas; no DXF, vazias.
7. Furo passante tem a saída digitada.

O que a revisão **não** confere: a profundidade da broca contra a da fresa no mesmo furo (C4), a aproximação contra o topo do bruto (C9) e a coerência do topo com o zero escolhido (C6).

A morsa é conferida à parte e só avisa. Ela mede abertura, pega, comprimento e invasão do mordente; erra no degrau aberto (C5).

## Orçamento

Tempo por peça: `T = (Tp + N × Tt) × (1 + s/100) + Tc`, onde `Tp` é o tempo simulado do programa, `N` o número de trocas, `Tt` o tempo de cada troca, `s` a folga em % e `Tc` o tempo de carga (`src/CncStudio.Core/Assist/Quote.cs:165`).

O tempo vem do trabalho de fresa do CAM ou do programa aberto no Code. O trabalho de torno não é uma origem própria: precisa ir antes ao Code (`src/CncStudio.App/Modules/AssistView.QuoteSource.cs`). A tela avisa quando o plano deixou partes da peça fora.

## Casos de falha

| Caso | O que acontece | Achado |
|---|---|---|
| Furo cego aberto por baixo | Fura por cima e atravessa | C3 |
| Furo cego grande | A fresa mergulha no cone deixado pela broca | C4 |
| Broca rasa e fresa funda na revisão | Aceito sem aviso | C4 |
| Rebaixo concêntrico | Fundo cônico, Ø cheio muito raso | C7 |
| Bruto mais alto que a peça | Sem faceamento; rápido no material, acusado pelo CAM | C9 |
| Nenhuma fresa alcança | Fica fora, com nota | `AssistFresa02Tests.Sem_fresa_que_alcance_o_degrau_fica_na_lista_do_que_falta` |

Detalhes e provas dos achados: resumo no [índice](README.md#achados-citados-nestes-documentos).

## Ideia para o TO-BE

- Ligar as profundidades da broca e da fresa do mesmo furo e escolher entrada em hélice quando sobra cone.
- Sugerir faceamento quando o bruto passa do topo.
- Ampliar para chanfro, rosca e acabamento.

## Questões pendentes

- Qualidade dos dados de corte de partida: sem comparação com catálogo.
- Se a carga lateral de 15% e os limites Ø12, Ø20 e 5 × Ø são bons na prática: são valores fixos sem fonte citada no código.
