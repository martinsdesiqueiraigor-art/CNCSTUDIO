# Roteiro T1 no .exe (peça-teste de torno)

Para rodar pela tela a cada ficha do torno. Arquivos em `tests/pecas-teste/T1/` (cópia em `Missoes Casillas\pecas-teste\T1`). O que não bater: anotar com o passo e a operação.

## A. Abrir e gerar
1. CAM → Torno → Abrir trabalho → `T1.casillas-job`. Faixa: perfil com 7 trechos (chanfro, Ø30, arco R2, face, Ø40, cone, Ø46), barra Ø50 × 90 com 1 mm na face, 9 operações.
2. Banco de torno: Ferramentas → Importar banco → `T1.casillas-ferramentas`; ativo no trabalho.
3. Código NC → Copiar: igual ao `T1.nc` (176 linhas desde a TORNO-FERR-01).
4. Avisos esperados: canal de face e sangramento "G-code novo, nunca rodado em máquina"; sangramento até o centro (a peça cai).

## B. DXF
1. Num trabalho de torno novo, "Abrir DXF" → `T1.dxf` (sem "Y em diâmetro"): o mesmo perfil do item A1.

## C. Code
1. "Enviar ao Code para simular" → ⏭ (fim) → 3D: barra Ø50 com o perfil, canal de alívio, rosca, furo Ø12, canal de face e a peça sangrada em Z−70.
2. Esperado hoje (achados): rápido marcado no material na linha 26 (recuo do faceamento: o simulador só corta na ponta); o canal de alívio só aparece no começo (o pacote já leva a largura do bedame desde a TORNO-FERR-01, mas o simulador ainda corta só no ponto: CODE-TORNO-01).

## D. Achados conhecidos (TESTE-T1-01)
1. Simulador do torno corta só na fatia da ponta (faceamento deixa a camada da frente; rápido em Z+0,5 conta como no material).
2. Raio da ponta do banco não muda o percurso (sem compensação do raio da ponta: TORNO-TNR-01). O cabeçalho já traz o R (TORNO-FERR-01).
3. ~~O comentário do bruto do torno não traz a posição~~: resolvido na TORNO-FERR-01 (`(BRUTO D50 X 90 EM Z1)`; parte E).
4. Bedame: a largura já vai no pacote e no cabeçalho (TORNO-FERR-01); o simulador ainda corta o canal só no ponto programado (CODE-TORNO-01).
5. Rosca sem canal de alívio não avisa (sugestão).
6. Um perfil só por trabalho: não há torneamento interno com perfil próprio nem escolha de trecho (TORNO-PERFIL-01).
7. ~~Rápido repetido e G1 parado~~: resolvido na TORNO-FERR-01 (o `G1 X10. Z-70.` do sangramento não é parado: desce de Ø10,4 a Ø10 depois do quebra-cavaco).

## E. Ferramenta de torno (TORNO-FERR-01)
1. Ferramentas → banco "T1 aluminio" → T2 → Geometria: Lado = Direita, Referência = Ponta teórica, Código ISO VCMT 160404, Raio de ponta 0,4, Código do suporte SVJCR 2525M16, Posição/corretor vazio e a linha "No programa: T0202". Ângulo de posição vazio (o T1 não cadastra).
2. "+ Nova ferramenta" (Geometria): Lado e Referência "ausente"; suporte, ângulo de posição e corretor vazios.
3. Corretor: na T2 digite 12 → a linha muda para "T0212" → Aplicar. No trabalho, escolha a T2 de novo no banco (operação 3, acabamento) → Código NC: `T0212 (Acabamento ext. R0.4)`. Volte o corretor a vazio, escolha de novo: `T0202`.
4. Código NC do T1 (sem mexer em nada): linhas 7 a 15 =
   - `(BRUTO D50 X 90 EM Z1)`
   - `(FERRAMENTA T1 DESBASTE-EXTERNO DCMT11T308 R0.8 DIR REF PONTA SUP SDJCR2525M11)`
   - `(FERRAMENTA T2 DESBASTE-EXTERNO VCMT160404 R0.4 DIR REF PONTA SUP SVJCR2525M16)`
   - `(FERRAMENTA T3 BEDAME-EXTERNO L3 DIR REF FRENTE SUP MGEHR2525-3)`
   - `(FERRAMENTA T4 ROSCA-EXTERNA A60 DIR REF PONTA SUP SER2525M16)`
   - `(FERRAMENTA T5 BROCA D6 A90)` e `(FERRAMENTA T6 BROCA D12 A118)`
   - `(FERRAMENTA T8 ...)` e `(FERRAMENTA T9 ...)` iguais à T3.
   Nenhum `G00` igual ao anterior em seguida (ex.: no faceamento sai um só `G00 X54. Z3.`).
5. Mudar o banco depois: no banco, troque o raio da T2 para 0,8 e Aplicar. O trabalho salvo continua com `R0.4` no cabeçalho. Na operação 3, a aba Ferramenta mostra "Do banco: VCMT 160404 · R0,4 · direita · ponta teórica · suporte SVJCR 2525M16 · T0202". Escolha a T2 de novo no banco → `R0.8`. (Desfaça depois: raio 0,4.)
6. Code sem pacote: copie só o `T1.nc` para uma pasta sem o `.casillas-cam` e abra no Code → a barra Ø50 × 90 aparece com a face em Z+1 (Z de −89 a +1).
