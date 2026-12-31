# Arquitetura do Casillas

Descreve o `dev` até o PR 415 (31/12/2026), igual à `main`. Como é feito hoje e para onde vai. O que fazer e em que ordem: [PLANO-MESTRE](PLANO-MESTRE.md).
O detalhe técnico, com arquivo e linha, está na [auditoria](auditoria-engenharia-casillas/README.md), que é a foto de 27/12.

## Hoje

Um programa só para Windows, com três módulos (Code, CAM e Assist) sobre a mesma biblioteca, o **Core**.

```mermaid
flowchart TB
  PECA["Peça: STEP, STL ou DXF"] --> CAM
  BANCO["Banco de ferramentas (F)"] --> CAM
  BANCO --> ASSIST
  CAM["CAM: calcula e gera o G-code"]
  ASSIST["Assist: sugere as operações"] --> CAM
  CAM --> CODE["Code: edita e simula"]
  CAM --> CONF["Conferidor de percurso"]
  ASSIST --> CONF
  CODE --> CONF
  CONF --> SIM["Simulação de material"]
  CODE --> SIM
  SIM --> LEITOR["Leitor de G-code"]
```

| Parte | O que faz | Onde fica |
|---|---|---|
| Code | Editor, simulação, setup e envio à máquina | `src/CncStudio.App` (`MainWindow*`, `Graphics/`, `Setup/`) |
| CAM | Operações de fresa e torno, pós Fanuc e Siemens | Core `Cam/`, `Cam3D/`; telas `JobView*` e `LatheJobView*` |
| Assist | Plano por regras fixas (não é IA) e orçamento | Core `Assist/`; telas `AssistView*` |
| Leitor de G-code | Lê o programa e vira movimentos; o CAM relê o que gerou | Core `Lexing/`, `Parsing/`, `Execution/` |
| Simulação | Tira material: grade de alturas, voxels (peça girada) e torno | Core `Simulation/` (`SimulationFactory`) |
| Conferidor | Rápido no material, corte na peça, programa igual ao percurso, descida a prumo | Core `Cam/PathCheck*.cs` |
| Bancos | Ferramentas de fresa e de torno, separadas | Core `Cam/ToolBank*.cs`; arquivos no PC do usuário |
| STEP | Lê o STEP e entrega triângulos | `src/CncStudio.Step` (OpenCASCADE) |
| Code web | O mesmo Core no navegador, sem as tabelas de idioma do .NET (`InvariantGlobalization`): erro de formato só aparece lá (PR 415). **De lado por decisão do Igor** | `src/CncStudio.Web` |

## Regras que não se quebram
1. **Uma simulação só** para Code e CAM, montada por `SimulationFactory`.
2. **Ferramenta sempre do banco.** O F identifica a ferramenta; o T é só a posição naquela peça.
3. **Na dúvida, "não conferido".** Nunca ✓ no que não foi conferido.
4. **Aviso grave trava o Gerar** na fresa, até o usuário liberar de propósito.
5. **Nada suposto.** Campo vazio fica vazio e impede gerar. Salvar nunca trava.
6. **Regra de usinagem mora no Core,** com teste. A tela só mostra. O Core não usa pacote de terceiros.
7. **O Assist não gera G-code.** Ele entrega operações e quem gera é o CAM.

## Alvo

É direção, não ordem de reescrever. Cada mudança só entra quando uma ficha aprovada precisar dela.

| Parte | Hoje | Alvo | O que falta |
|---|---|---|---|
| Simulação | Montagem única no Code, na conferência e no Validar (PR 397) | Um caminho só, sem exceção | O bruto por operação do CAM (`CamStockTimeline`) ainda monta o simulador por conta própria, com as mesmas regras |
| Conferidor | No CAM da fresa, no Code do Windows e no Assist (PRs 392 e 393) | Tudo o que se move é conferido | Morsa e porta-ferramenta (parado), corte em face girada, CAM do torno |
| Trava do Gerar | Na fresa | Decidir se vale no torno | Decisão do Igor |
| Várias fixações na fresa | A sobra passa de uma fixação para a outra com a forma que ficou (`CarriedStock`). O programa leva uma linha com o giro, e o Code vira a peça no M00 (PRs 404 a 406, 412) | Também no torno em dois lados | Estudo, sem ordem |
| 4º eixo no CAM | O programa leva o centro do eixo; o Code gira a peça | O 3D do CAM também gira | Ficha em duas etapas, sem ordem ainda |
| Material entre operações | Entra no cálculo só no resto 2D, no resto 3D e em "começar no material" | Toda operação pode receber o que sobrou | Ficha grande |
| Faceamento no Assist | Primeira operação do plano quando o bruto sobe acima da peça (`PlanInput.StockAbove`). O retângulo do bruto entra como contorno a mais (`PlanResult.StockOutline`), e o já usinado é lido sem a sobra (`PlanDone.Faced`) (PR 411) | O plano da peça inteira, dividido por fixação | Os outros dois PRs da PECA-INTEIRA-01; no DXF, ainda não sugere |
| Reconhecimento da peça | Furos, rebaixos e regiões com nome fixo numa regra só (`HoleRecognizer`, `PartRegions`), com a malha. CAM e Assist mostram os mesmos nomes; o digitado fica no trabalho (`RegionNames`, campo `regionNames`) | Um reconhecimento só, com o mesmo nome nas duas telas | Nada. Feito na PECA-EXATA-01B (PRs 408 e 409, C8) |
| Situação das regiões no CAM | `RegionMarks` junta por onde a região abre e a leitura do já usinado (`PlanDone`), lida fora da tela a cada mudança; `JobView` pinta a árvore e o 3D e guarda a escolha de cada fixação só na memória (CAM-ASSIST-01, PR 413) | O painel do Assist no CAM analisa as regiões escolhidas | O painel, que não começou |
| Superfície do CAD | Triângulos, mais finos no acabamento 3D de STEP (PR 396) | Faces exatas junto dos triângulos | A ponte em C++ passou no teste (PR 395), mas nada no produto a usa |
| Banco no Core | O bloqueio de ferramenta fora do banco está só na tela | O Core também recusa | Achado A16 |
| Configuração do usuário | Um arquivo só, gravado por troca (`GuardedTextFile`), com cópia da última abertura boa e aviso se estragar (PR 399) | Continua assim | Nada |
| Pós-processador | Fanuc e Siemens no código | Continua assim | Só separar em arquivo quando houver uma terceira máquina real |

Os códigos (A16, C7...) estão na [lista de defeitos](auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md).

## O que não vamos fazer agora
Reescrever, dividir o Core em várias bibliotecas, trocar o motor gráfico ou pôr IA no Assist.
