# Roteiro T1 no .exe (peça-teste de torno)

Para rodar pela tela a cada ficha do torno. Arquivos em `tests/pecas-teste/T1/` (cópia em `Missoes Casillas\pecas-teste\T1`). O que não bater: anotar com o passo e a operação.

## A. Abrir e gerar
1. CAM → Torno → Abrir trabalho → `T1.casillas-job`. Faixa: perfil com 7 trechos (chanfro, Ø30, arco R2, face, Ø40, cone, Ø46), barra Ø50 × 90 com 1 mm na face, 10 operações (desde a TORNO-PERFIL-01: Peça com contorno de fora, furo e face; operação 8 "INTERNO D18").
2. Banco de torno: Ferramentas → Importar banco → `T1.casillas-ferramentas`; ativo no trabalho.
3. Código NC → Copiar: igual ao `T1.nc` (182 linhas desde a TORNO-TNR-01).
4. Avisos esperados: canal de face e sangramento "G-code novo, nunca rodado em máquina"; sangramento até o centro (a peça cai).

## B. DXF
1. Num trabalho de torno novo, "Abrir DXF" → `T1.dxf` (sem "Y em diâmetro"): o contorno de fora do item A1, o furo (5 trechos) e a face (camadas FORA, FURO e FACE).

## C. Code
1. "Enviar ao Code para simular" → ⏭ (fim) → 3D: barra Ø50 com o perfil, canal de alívio, rosca, interno Ø18 × 15, furo Ø12, canal de face e a peça sangrada em Z−70.
2. Canal de face (TORNO-BEDAME-FACE-01): no 3D, anel Ø21–27 com 3 mm de fundo na face, entre o furo Ø18 e o Ø30; o furo continua inteiro. Nenhum rápido marcado na linha 162 (`G00 X27. Z2.`).
3. Esperado hoje (achados): rápido marcado no material na linha 26 (recuo do faceamento: o simulador só corta na ponta); o canal de alívio só aparece no começo (o pacote já leva a largura do bedame desde a TORNO-FERR-01, mas o simulador ainda corta só no ponto: CODE-TORNO-01).

## D. Achados conhecidos (TESTE-T1-01)
1. Simulador do torno corta só na fatia da ponta (faceamento deixa a camada da frente; rápido em Z+0,5 conta como no material).
2. ~~Raio da ponta não muda o percurso~~: resolvido na TORNO-TNR-01 (compensação no computador nas operações 2 e 3; parte F).
3. ~~O comentário do bruto do torno não traz a posição~~: resolvido na TORNO-FERR-01 (`(BRUTO D50 X 90 EM Z1)`; parte E).
4. Bedame: a largura já vai no pacote e no cabeçalho (TORNO-FERR-01); o simulador ainda corta o canal só no ponto programado (CODE-TORNO-01).
5. Rosca sem canal de alívio não avisa (sugestão).
6. ~~Um perfil só por trabalho~~: resolvido na TORNO-PERFIL-01 (contorno de fora, furo e face; trechos e limites por operação; parte G).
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
   - `(FERRAMENTA T8 BEDAME-FACE L3 DIR REF FRENTE SUP MGEHR2525-3)` (bedame de face desde a TORNO-BEDAME-FACE-01) e `(FERRAMENTA T9 ...)` igual à T3.
   Nenhum `G00` igual ao anterior em seguida (ex.: no faceamento sai um só `G00 X54. Z3.`).
5. Mudar o banco depois: no banco, troque o raio da T2 para 0,8 e Aplicar. O trabalho salvo continua com `R0.4` no cabeçalho. Na operação 3, a aba Ferramenta mostra "Do banco: VCMT 160404 · R0,4 · direita · ponta teórica · suporte SVJCR 2525M16 · T0202". Escolha a T2 de novo no banco → `R0.8`. (Desfaça depois: raio 0,4.)
6. Code sem pacote: copie só o `T1.nc` para uma pasta sem o `.casillas-cam` e abra no Code → a barra Ø50 × 90 aparece com a face em Z+1 (Z de −89 a +1).

## F. Compensação do raio da ponta (TORNO-TNR-01)
1. Operação 3 (acabamento, T2) → aba Estratégia: no alto, "Compensação do raio da ponta" com **No computador** em laranja e a linha de ajuda. Sob o desenho: "Info: compensação no computador R0,4 (ponta teórica)."
2. Código NC do acabamento (depois de `(ACABAMENTO EXTERNO)`): começa `G00 X27.2` / `G01 Z0.166 F0.1`; o arco do ombro sai `G02 X33.2 Z-25. I1.6 K0.` (R2 − 0,4); Ø30, Ø40 e Ø46 continuam `X30.`, `X40.`, `X46.`; o cone sai `G01 X45.966 Z-55.285`. No desbaste (T1, R0,8) o arco sai `I1.2`.
3. Clique **No comando**: a linha Info muda para "compensação no comando (G42, R0,4 no corretor, só no acabamento)"; no código, `G42` antes do acabamento e `G40` depois, o perfil volta a `X34. Z-25. I2.` e o cabeçalho ganha `(T2 COMPENSACAO NO COMANDO: R0.4 NO CORRETOR, PONTA 3)`.
4. Clique **Nenhuma**: Info em amarelo e o aviso "Sem compensação do raio da ponta…" na lista. Volte para **No computador**.
5. Banco: T2 com raio 0,8 → Aplicar; na operação 3, escolha a T2 de novo: só o acabamento muda (arco `I1.2`). Desfaça (raio 0,4 e escolher de novo).
6. Operação de torneamento nova (Operações ▾ → torneamento): nasce com **No computador**; sem ferramenta do banco com raio e referência, fica com o erro "Falta o raio da ponta ou a referência…".
7. No Code (achado 1, ainda aberto): o cone simulado fica em Ø42,5 no meio, porque o simulador corta só pela ponta programada; na máquina a pastilha deixa Ø43.

## G. Contornos, trechos e limites (TORNO-PERFIL-01)
1. Abra o `T1.casillas-job`: na árvore, "Peça" com Contorno de fora (7 trechos), Furo (5 trechos) e Face, e as 10 operações; no desenho, o contorno de fora em azul, o furo em verde, a face em lilás e a barra tracejada.
2. Operação 2 (DESBASTE EXTERNO) → aba **Geometria** → "Selecionar trechos" e marque 2 a 5 (ou clique nos trechos no desenho): os mesmos trechos ficam em laranja, com "início", "fim" e a área em laranja claro; a linha Info diz "desbaste dos trechos 2 a 5 (Z−1 a Z−45)…". No código, o desbaste só corta entre Z−1 e Z−45. Em "Z de trás" digite −30: a linha tracejada aparece e o corte para em Z−30. Volte para "Perfil completo" e apague o −30.
3. Operação 8 (INTERNO D18, T7): modo Interno, trechos 1 a 3 do furo (chanfro, Ø18 e ombro). No código, `T0707`, `G71` com `U-0.4` e o perfil de `X19.8` até `X12.8 Z-15.`; o Code mostra o Ø18 × 15 e o Ø12 da broca depois dele.
4. Na operação 2, marque só os trechos 1 e 3: a operação fica amarela com "Os trechos escolhidos precisam ser seguidos" e o rodapé "Falta Trechos seguidos"; Salvar continua funcionando. Marque o 2 também: volta a gerar.
5. Abra um trabalho antigo (`torno-eixo` dos exemplos): perfil completo, gera igual ao de antes.


## H. Castanha, folga, Validar e Sequência (TORNO-PERFIL-02)
1. Abra o `T1.casillas-job`. Preparação › Fixação: castanhas, Ø50, preso 13, balanço 77, "Frente da castanha" −76 e "Folga mínima" 2. Bruto: "Barra maciça", Ø50 × 90, face Z1.
2. Operações › Perfil: castanha cinza de Z−76 a Z−89 com "castanha · frente Z−76 · folga 2", faixa âmbar da folga, faixa vermelha do sangramento (Z−70 a Z−73) e as cotas 70 (peça), 90 (bruto, +1 na face), Ø46 e Ø50.
3. Faixa › CONFERIR › **Validar**: todas as linhas ✓ com um perfil de máquina ativo (sem perfil, só a rotação fica "!"); "Corte vai até Z−73: 3 mm da castanha (op. 10, SANGRAR)" e "G00 no material: nenhum (simulação)".
4. Mude a folga mínima para 5: a linha do corte vira "!" e Gerar continua. Apague a folga: "Folga não verificada: falta a folga mínima". Volte para 2.
5. Bruto › Tubo, Ø interno 20: comentário `BRUTO D50 X D20 X 90 EM Z1` no código; um Faceamento novo nasce com Ø interno 20. Ø interno 50 é recusado. Volte para Barra maciça.
6. Operações › **Sequência**: 10 linhas. Apague o avanço do acabamento da op. 3: a célula fica amarela e o Estado diz "Incompleta: Falta Avanço do acabamento"; Desfazer volta. ▲ ▼ mudam a ordem; o sangramento (🔒) fica por último.
7. `T1.nc` não muda (o teste da peça confere).

## I. Simulador pela pastilha e pelo suporte (CODE-TORNO-01)
1. Code › abrir `tests/pecas-teste/T1/T1.nc` e simular até o fim: a peça fica igual à de antes; nenhum "G00 no material" nem "aresta de trás".
2. Ainda na T1: nenhum aviso de suporte. A T7 é a barra Ø8 (S08H-SCLCR06, pastilha CCMT060204), que cabe no pré-furo Ø12; no 3D a barra aparece com Ø8.
3. Abrir `tests/pecas-teste/CODE-TORNO-01/aresta-de-tras.nc` (VCMT descendo um ombro a 90°): o botão mostra "1 aresta de trás"; ao simular, o Ø40 atrás do mergulho baixa (a pastilha corta) e o G00 da linha 15 avisa.
4. Abrir `tests/pecas-teste/CODE-TORNO-01/suporte-no-furo.nc` (barra Ø16 num furo Ø12): o botão mostra "suporte" na linha 12.
5. CAM torno › T1 › Validar: aparecem "Suporte" e "Pastilha" ao lado de "G00 no material".
6. Web (prévia): os mesmos três programas mostram os avisos no botão ⚠ da barra da simulação, no 3D.

## J. Perfil pelo modelo 3D (TORNO-3D-01)
1. CAM torno › Preparação › **Abrir 3D (STEP ou STL)…** › `tests/pecas-teste/T1/T1.stl`: o cartão Peça diz "Perfil: 7 trecho(s), Z 0 a -70, Ø 28 a 46" e "Do modelo 3D T1.stl (eixo Z)". Aparecem "Eixo de giro" e "Virar a peça".
2. Operações › Perfil: contorno de fora (7 trechos, com o raio R2), furo (5) e face com o canal (5), iguais aos do `T1.dxf`. O código gerado é o mesmo do `T1.nc`.
3. Marque "Virar a peça": o Ø46 passa para a frente (Z0). Desmarque. Eixo X ou Y: "O modelo não parece de revolução em torno do eixo…". Volte para Automático.
4. Salve, feche e abra o trabalho: o cartão ainda diz "Do modelo 3D T1.stl (eixo Z)". Trocar o eixo agora pede para abrir o arquivo de novo.
5. Abrir DXF ou "Usar estes pontos": somem a linha do modelo e os campos de eixo e virar.
6. Um STEP de peça torneada (do SolidCraft ou de outro CAD) abre do mesmo jeito. Peça com rasgo de chaveta ou furo transversal: aviso "Não é de revolução entre Z… e Z…".

## K. Rebaixo, resto e Validar novo (TORNO-RESTO-01)
1. CAM torno › T1 › Validar: três linhas novas, todas ✓: "Alcance da pastilha: nenhum rebaixo fora do alcance", "Rosca com alívio: o fim do passe não bate em ressalto" e "Balanço da barra interna: até 1,9×Ø (aço até 4×Ø)". Gerar dá o mesmo `T1.nc`.
2. Abrir o trabalho `EIXO-REBAIXO.casillas-job` (pasta do projeto, `torno-resto-01/`): eixo com rebaixo de 60°, DCMT (desbaste e acabamento) e VCMT "Só o resto".
3. Op. 1 › Geometria › Rebaixo e resto: "Alcance desta pastilha: 30° (DCMT 55°, suporte SDJCR 93°)", Rebaixo "Parar onde a pastilha não alcança" e a nota "Fica resto em Z-20 a Z-28,7 (14,4 mm²)". No Perfil, o resto aparece hachurado em laranja, com a reta do alcance tracejada.
4. Op. 1 em "Mergulhar até o fundo": a nota vira "a aresta de trás corta a peça" e, no Code, o programa simulado acusa a aresta de trás. Volte para "Parar…".
5. Op. 3: "Corta o resto em Z-20 a Z-28,7 (…), alcance até 30°" e "Esta pastilha ainda deixa resto em Z-20 a Z-24,2" (a VCMT desce até 50°, o rebaixo tem 60°). Simular no Code: só esse pedacinho fica.
6. Validar: "Alcance: op. 3 corta o resto da op. 1" ✓ e o aviso da op. 3. Desmarcar "Só o resto" na op. 3: a op. 1 avisa "fica resto … sem operação Só o resto depois".
