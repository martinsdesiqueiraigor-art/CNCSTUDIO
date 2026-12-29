# CODE: editor e simulador

> **Foto de 27/12/2026.** Parte dos defeitos citados aqui já foi corrigida: ver a [situação de cada um](../CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026).

Commit auditado: 0d5765b

| Documento | Assunto |
|---|---|
| [arquitetura-code.md](arquitetura-code.md) | Componentes, fluxo e diferenças entre web e desktop |
| [interpretador-gcode.md](interpretador-gcode.md) | Cada G e M: suportado, ignorado ou errado |
| [simulacao-cnc.md](simulacao-cnc.md) | Trajetória, tempo, colisões, limites e desempenho medido |
| [remocao-material.md](remocao-material.md) | Algoritmos, resolução e erro medido |
| [CAM/05](../CAM/05-estoque-evolutivo.md), [06](../CAM/06-simulacao-virtual.md), [07](../CAM/07-motor-grafico.md) | Estoque, simulação no CAM e motor gráfico |

## Estado das funções

| Função | Desktop | Web | Classificação |
|---|---|---|---|
| Leitura Fanuc | Sim | Sim | Parcial: G74/G76/G87/G88 de fresa, G68, G52 e outros não |
| Leitura Siemens | Sim | Sim | Parcial: SUPA, `AC()` em I/J, ROT e a maioria dos ciclos não |
| Leitura MCS 500 | Sim | Sim | Parcial: ciclos 22, 23, 24 e 33 |
| Macro e subprograma | Sim | Sim, sem arquivo externo | Validada (`InterpreterTests`, `MacroInterpreterTests`) |
| Furação fixa | Sim | Sim | Validada (`DrillingCycleTests`) |
| Ciclos de torno | Sim | Sim | Parcial: falta o formato de 1 bloco |
| G41/G42 | Fresa | Fresa | Parcial: sem conferência de interferência |
| Remoção em mapa de alturas | Sim | Sim | Validada |
| Remoção em voxel (peça girada) | Sim | Sim | Volume validado; G00 no material ausente |
| Remoção no torno | Sim | Sim | Validada |
| G00 no material | Sim | Sim | Parcial: não vê a primeira descida depois de G28/G53 |
| Limites de curso | Sim | Não | Validada no Core |
| Tempo estimado | Sim | Sim, com rápido padrão | Validada na conta, sem aceleração |
| Conferência da fixação | Sim | Não encontrada | Parcial (`SetupReviewTests`) |
| Colisão com máquina, porta ou haste da fresa | Não | Não | Ausente |
| Desenho 3D | OpenGL | three.js | Não validada nesta auditoria: nenhuma tela foi aberta |

"Validada" quer dizer teste automático que passou nesta execução ou prova rodada aqui. Nada foi conferido em máquina real.

Suíte do Core nesta execução: 3.573 passaram, 2 foram puladas (`Core.trx`). Os testes do App abortaram por falta de tela.

## Os quatro pontos mais sérios

1. O simulador descarta a primeira descida depois de G28 ou G53, e o Validar do CAM pode dar ✓ com colisão.
2. Com a peça girada, nenhum rápido no material é acusado.
3. G41 para G42 sem G40 desenha o lado errado.
4. Contorno mais estreito que a fresa gera sobrecorte sem aviso.

## Questões pendentes

- Abrir as duas telas com os mesmos programas e comparar os avisos.
- Testes do App com tela virtual.
