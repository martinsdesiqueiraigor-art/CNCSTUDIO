# Integração entre CAM, Code e Assist

> **Foto de 27/12/2026.** Parte dos defeitos citados aqui já foi corrigida: ver a [situação de cada um](../CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026).

Commit auditado: 0d5765b

Os três produtos são módulos do mesmo programa e usam a mesma biblioteca, `CncStudio.Core`. Não há serviço, banco de dados ou rede entre eles.

| Documento | Assunto |
|---|---|
| [arquitetura-integracao.md](arquitetura-integracao.md) | Interfaces, eventos e dependências |
| [fluxo-de-dados.md](fluxo-de-dados.md) | Da peça STEP até a simulação, com o que muda em cada passo |
| [modelos-compartilhados.md](modelos-compartilhados.md) | Modelos, formatos de arquivo e duplicações |

Ver também [ASSIST](../ASSIST/README.md), [CAM](../CAM/README.md) e [CODE](../CODE/README.md).

## Resumo

| Ligação | Meio | Estado |
|---|---|---|
| CAM para Assist | Objetos em memória | Validada no Core; tela não validada |
| Assist para CAM | `CamOperationSpec` em memória | Validada no Core; tela não validada |
| CAM para Code, por botão | Texto do G-code e pacote `CamHandoff` | Validada no Core: `CamHandoffTests` (40) e `CamHandoffCodeTests` (27) |
| CAM para Code, por arquivo | `.nc` ou `.mpf` e, ao lado, `.casillas-cam` | Validada: `CamHandoffCodeTests.Arquivo_ao_lado_salvar_salvar_como_abrir_e_renomear` |
| CAM para Code, só com o G-code | Comentários de bruto e ferramenta | Parcial: perde parte dos dados |
| Code para CAM | Não há caminho que leve o programa editado de volta | Ausente |
| Code para Assist | Só tempo e número de trocas, para orçar | Validada a conta: `QuoteProgramTests` |

O ponto mais grave desta área: a mesma conferência de rápido no material serve ao CAM e ao Code e deixa passar o primeiro movimento (achado C1, em [fluxo-de-dados.md](fluxo-de-dados.md#onde-a-simulação-pode-enganar)).

## Questões pendentes

- Nenhum teste de tela rodou nesta auditoria.
