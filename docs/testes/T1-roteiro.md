# Roteiro T1 no .exe (peça-teste de torno)

Para rodar pela tela a cada ficha do torno. Arquivos em `tests/pecas-teste/T1/` (cópia em `Missoes Casillas\pecas-teste\T1`). O que não bater: anotar com o passo e a operação.

## A. Abrir e gerar
1. CAM → Torno → Abrir trabalho → `T1.casillas-job`. Faixa: perfil com 7 trechos (chanfro, Ø30, arco R2, face, Ø40, cone, Ø46), barra Ø50 × 90 com 1 mm na face, 9 operações.
2. Banco de torno: Ferramentas → Importar banco → `T1.casillas-ferramentas`; ativo no trabalho.
3. Código NC → Copiar: igual ao `T1.nc` (186 linhas).
4. Avisos esperados: canal de face e sangramento "G-code novo, nunca rodado em máquina"; sangramento até o centro (a peça cai).

## B. DXF
1. Num trabalho de torno novo, "Abrir DXF" → `T1.dxf` (sem "Y em diâmetro"): o mesmo perfil do item A1.

## C. Code
1. "Enviar ao Code para simular" → ⏭ (fim) → 3D: barra Ø50 com o perfil, canal de alívio, rosca, furo Ø12, canal de face e a peça sangrada em Z−70.
2. Esperado hoje (achados): rápido marcado no material na linha 27 (recuo do faceamento: o simulador só corta na ponta); o canal de alívio só aparece no começo (o pacote não leva a largura do bedame).

## D. Achados conhecidos (TESTE-T1-01)
1. Simulador do torno corta só na fatia da ponta (faceamento deixa a camada da frente; rápido em Z+0,5 conta como no material).
2. Raio da ponta do banco não muda o programa (sem compensação do raio da ponta; o cabeçalho não traz o R).
3. O comentário do bruto do torno não traz a posição: sem o `.casillas-cam` o Code não monta a barra.
4. Bedame sem largura no pacote/cabeçalho: o simulador corta o canal só no ponto programado.
5. Rosca sem canal de alívio não avisa (sugestão).
6. Um perfil só por trabalho: não há torneamento interno com perfil próprio nem escolha de trecho (TORNO-PERFIL-01).
