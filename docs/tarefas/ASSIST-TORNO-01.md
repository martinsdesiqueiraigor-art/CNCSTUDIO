# ASSIST-TORNO-01: plano sugerido para o torno

Aprovada pelo Igor em 22/12, com rosca e canal de alívio fora do plano (ficam no CAM). Tela aprovada em 22/12.

## Objetivo
O Assist sugere as operações do torno a partir do perfil que já está no Trabalho torno do CAM. Na peça T1, cobre 8 das 10 operações.

Tamanho: G. Base: dev. Ramo: ajuste-ASSIST-TORNO-01.

## Plano por fatia
1. Material: campos de torno na biblioteca do Assist, vazios até o usuário preencher.
2. Plano: as operações e a ordem saem do perfil, da barra e da face.
3. Ferramentas: escolha pelo banco ativo do torno e lista do que falta.
4. Tela: Torno no Assist, com Aplicar (imagem aprovada antes).
5. Fechamento: T1, suíte do Core, fotos, `docs/produtos/assist.md` e a Volta.

## Limites
- O cálculo das operações e o pós-processador do torno não mudam.
- Os 8 G-codes de referência, `T1.nc`, `T1.casillas-job` e `T1.casillas-ferramentas` não mudam. Nenhum teste existente muda.

## Fora
Rosca, canal de alívio, ferramenta motorizada, segunda fixação, tubo, contraponta, rebaixo que precise de segunda pastilha e leitura de desenho dentro do Assist.
