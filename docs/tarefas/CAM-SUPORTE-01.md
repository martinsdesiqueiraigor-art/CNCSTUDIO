# CAM-SUPORTE-01: porta-ferramenta na fresa

Aprovada pelo Igor em 22/12, com o plano por fatia; aviso só quando o porta encosta. Tamanho G. Base: dev em 61bfc23. Ramo: ajuste-CAM-SUPORTE-01.

**Objetivo:** o Validar da fresa diz se o porta-ferramenta encosta no material, e em qual operação. Não trava o Gerar e não muda o G-code.

- O banco da fresa ganha **Balanço (fora do porta)**, em mm; vazio fica vazio.
- A conferência compara o porta (cilindro com o Ø do banco, a partir do balanço) com o material, operação por operação.
- Sem Ø do porta ou balanço, ou com a peça girada, a linha diz "não conferido". Nunca ✓ sem dado.
- Fora: morsa e grampos, haste da ferramenta, torno e Code.

**Fatias:** 1. banco (campo e arquivo). 2. Core (conferência). 3. tela (linha no Validar).
**Testes:** só novos. Os 8 G-codes não mudam. O banco da F1 só muda com medidas passadas pelo Igor (não foram).
