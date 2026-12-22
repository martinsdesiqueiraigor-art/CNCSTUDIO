> Modelo antigo, dos agentes externos. Ficha nova usa `_MODELO.md`, com base no `dev`.

# Tarefa <ID>: <título curto>

ID por produto: `CODE-`, `MACRO-`, `CAM-`, `ACAD-`, `BIB-`, `FERR-` + número.

**Para:** GPT / DeepSeek / Claude  **Ramo base:** `main`  **Ramo da entrega:** `ext-<agente>-<tarefa>`

## Objetivo
Uma ou duas frases: o que deve existir no fim.

## Pode mexer em
- `caminho/da/pasta/` (só isto)

## Entregas
1. …
2. …

## Pronto quando
- [ ] critério objetivo 1 (ex.: 20 programas em `samples/exemplos/fanuc-fresa/`, todos com cabeçalho)
- [ ] critério objetivo 2
- [ ] PR aberto com a lista do que foi feito

## Fora do escopo
- …

## Referências
- Links ou arquivos de exemplo a imitar.

## Volta (o agente responde assim, no PR)
```
ID:
O que foi feito (até 5 linhas):
Arquivos alterados/criados:
Testes: rodados / resultado / não rodados e por quê
Decisões tomadas (só as autorizadas):
Pendências e dúvidas (A definir):
Riscos ou contradições encontradas:
Próximo passo sugerido (1):
```
Conteúdo técnico vai como `rascunho`. Não escolha por omissão: o que não foi decidido fica **A definir**.
