# 06. Simulação dentro do CAM

Commit auditado: 0d5765b

O interpretador e os simuladores são os do Code: ver [CODE/simulacao-cnc.md](../CODE/simulacao-cnc.md). A passagem do CAM ao Code está em [INTEGRATION](../INTEGRATION/README.md).

## O CAM simula o G-code, não a trajetória interna

O percurso calculado (`ToolMove`) serve para desenhar e gerar o texto. A remoção de material sempre passa pelo pós e pelo interpretador.

| Simulação | Entrada | Onde | Ferramentas e bruto |
|---|---|---|---|
| Bruto por operação | G-code de cada operação, gerado à parte | `src/CncStudio.Core/Cam/CamStockTimeline.cs:215-378` | Do trabalho e do banco |
| G00 no material, Validar | Programa final inteiro | `src/CncStudio.Core/Cam/CamJobValidation.Simulation.cs:16-36` | Lidos do cabeçalho do programa |
| Bruto por operação no torno | Programa final | `src/CncStudio.Core/Cam/LatheStockTimeline.cs:62-133` | Do cabeçalho |
| Enviar ao Code | Programa final e pacote | Ver INTEGRATION | Do pacote |

```mermaid
flowchart TD
    A["Trajetória interna (ToolMove)"] --> B["Pós-processador"]
    B --> C["G-code de uma operação"]
    B --> D["Programa final"]
    C --> E["Interpretador + remoção: bruto por operação"]
    D --> F["Interpretador + remoção: Validar"]
    D --> G["Code"]
    E --> H["Avisos do CAM"]
    F --> H
```

**Vantagem:** erro do pós que mude a geometria aparece na simulação. **Limite:** o mesmo interpretador lê tudo. Se ele entende um código errado, CAM e Code erram juntos.

## O que o CAM confere

| Conferência | Fresa | Torno |
|---|---|---|
| G00 no material | Sim, com a falha B1. Peça girada: "não conferido" | Sim (`LatheJobValidation.cs:325`) |
| Porta-ferramenta | Cilindro, só com mapa de alturas (`CamStockTimeline.Holder.cs:39`) | Suporte |
| Corte além da peça | Sim, vista de cima | Alcance da pastilha |
| Material mais alto que o corte da fresa | Sim (`CamStockTimeline.Wall.cs:29`) | – |
| Morsa, grampos, haste, cursos | Não | Não; castanha por folga |

O Validar só informa, não trava a geração.

## Falha principal: ✓ com rápido no material (B1, Crítica)

O pós escreve `G91 G28 Z0` (Fanuc) ou `G0 G53 Z0` (Siemens) em cada troca (`CamPost.cs:292`). O interpretador descarta o primeiro bloco com Z depois disso. O simulador também não acusa o movimento de índice 0.

Prova `cam3`: bruto com 5 mm de sobra em cima, um furo, aproximação em Z2.

| Caso | G-code | Na máquina | Validar |
|---|---|---|---|
| Z seguro 3, 1 furo | `G0 X15. Y15.` / `G43 H2 Z3.` | Rápido entra 2 mm no bruto | **✓ G00 no material: nenhum** |
| Z seguro 50, 1 furo | `G98 G81 … R2.` | Rápido até R entra 3 mm | **✓ G00 no material: nenhum** |
| Siemens, Z seguro 3, 1 furo (prova `extra`) | `G0 G53 Z0` … `G0 Z3` | Rápido entra 2 mm | `RapidsInStock` vazio |
| Z seguro 50, 2 furos | O mesmo ciclo em 2 pontos | Os dois entram | ✗ só na linha do 2º furo |

A prova usou uma ferramenta fora do banco, e o Validar pediu para escolhê-la. Isso não muda a linha do G00. Nenhuma regra que compare a altura segura ou de aproximação com o topo do bruto apareceu na lista do Validar.

## Classificação

| Função | Classificação | Prova |
|---|---|---|
| Simular por operação | Validada | `CamStockTimelineTests` (18) |
| Bruto por operação igual ao do programa inteiro | Validada | `Bruto_depois_da_ultima_igual_ao_programa_inteiro` |
| G00 no material | Parcial | `CamRapidInStockTests` (3), `CamJobValidationRapidsTests` (3); B1 |
| Porta-ferramenta | Validada nos casos simples | `CamSuporte01CheckTests` (4) |
| Peça girada | Parcial: remove, não confere G00 | `CamStockTimelineTests.Peca_girada_usa_voxels` |

Tempo medido do `CamStockTimeline.Compute` em trabalhos de referência com 5 a 7 operações: 52 a 259 ms (prova `cam`, uma execução).

## Ideia para o TO-BE

- Comparar altura segura e de aproximação com o topo do bruto antes de gerar.
- Tratar a primeira descida como vertical a partir de cima.

## Questões pendentes

- A tela do Validar não foi aberta: a prova chamou as classes do Core.
