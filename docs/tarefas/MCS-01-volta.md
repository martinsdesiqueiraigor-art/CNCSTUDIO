# Volta MCS-01 (S1 e S2): Code lê programa do MCS série 500 (torno)

Igor escolheu (10/12, cartão da ficha): só S1 e S2 agora; ciclos (S3, S4) depois de ele ver o resultado.

## O que mudou
**S1 dialeto MCS**
- `Dialect.Mcs` e `DialectDetector.Detect(nome, texto)`: programa com 2 ou mais blocos nativos (CYC CALL, POS, POL, LBS SET) abre como MCS; `.mpf/.spf` continuam Siemens.
- `McsTranslator` (Core): traduz o MCS para ISO de torno **linha por linha** e o mesmo interpretador do Fanuc desenha. Avisos, passo a passo e "ir à linha" apontam para a linha escrita pelo usuário. Colunas dos avisos do MCS marcam a linha toda.
- ISO misturado: `:G54`, `:G42/:G40`, `:T1 D1` (vira T0101), `:F0.2` sozinho (próximos POS em avanço), G71 = mm, G95/G94 = por rotação/minuto, G90/G91 = absoluto/incremental. G20 do MCS: só informa "X em diâmetro".
- `CYC CALL 0` (início), `CYC CALL 2` (M, S, T, D), `%0.103`, número de bloco `:0009.`.
- Códigos M da apostila: M13/M14/M15, M58 (Vcc → G96), M59 (rpm → G97, ou limite G50 com Vcc ativa), M90/M91/M92 (comp. de raio); placa, contraponto, gamas e M97 não mexem no desenho.
- Opção "MCS" no seletor "Controle" do Code desktop e web; a web lembra a escolha.

**S2 movimentos e perfil**
- `POS` / `POS L` com XA/ZA (absoluto), XI/ZI (incremental), X/Z sem letra seguem G90/G91; aceita "X A 15.000" e "Z A - 13.000". F0 = rápido, F > 0 = avanço.
- `POL` (centro) + `POS CH` / `POS C H` (horário, G02) e `POS CAH` / `POS C AH` (anti-horário, G03), com o centro exato (I/K).
- `RND` / `RND R` e `CHF`: raio e chanfro no canto entre o movimento anterior e o próximo.
- `LBS SET n` / `LBS ST n` depois do fim do programa = sub-rotina; `LBR CALL n` / `LBC CL n` chama.
- Parâmetros dos ciclos 3, 22, 23, 24, 33, 34 já são lidos e guardados (`McsCycle`) para a S3/S4; hoje o ciclo avisa "ainda não é simulado".

## Conferido
- 11 testes novos em `Mcs01Tests` com o programa real da foto do Igor (transcrito como está): detecção, uma linha por linha, torno, só os 5 avisos esperados (3 ciclos + `FO` + `ZA` sem valor), faceamento, perfil com arco R8 pelo POL via LBR CALL, arco anti-horário e incremental, formato do artigo COBEF 2013, RND/CHF, avisos de bloco desconhecido/REP/arco sem sentido, parâmetros do CYC CALL 22 e 24.
- Suíte do Core: 2592 passaram, 2 pulados (inclui `CamJobGoldenTests`, 8 G-codes sem mudança).
- Solução e `CncStudio.Web` compilam sem aviso.
- Fotos 1280×720 do desktop sem tela (Controle = MCS detectado, 0 erros): programa real e perfil chamado com LBR CALL.

## Não deu para conferir
- .exe no Windows e a web publicada (dev preview depois do merge).
- Comportamento real da máquina em pontos sem fonte: REP do LBR CALL (desenha 1 vez e avisa), LBS SET no meio do programa (desenha no lugar, avisa), CYC CALL 1/4 (avisam), comentário no MCS (bloco desconhecido avisa).
- Depois de um ciclo, o programa real volta a Ø150 Z150 sem F0: o Code desenha em avanço (modal), como está escrito.

## Testes alterados
Nenhum teste existente mudou.

## Decisões pendentes
- S3 (CYC CALL 24/34/23/1/4 + LBR REP) e S4 (CYC CALL 33/3/22): esperam o OK do Igor depois de ver esta parte.

---

# Volta MCS-01 S3: desbaste (CYC CALL 24) e furação profunda (CYC CALL 23)

Igor testou S1/S2 na prévia ("Testado e ok", 11/12) e pediu para seguir.

## O que mudou
- **CYC CALL 24 DLONG**: vira, nas próprias linhas do ciclo, `G00 X0 Z0` + `G71 U(INCR)` + `G71 P Q U(SOBREMX) W(SOBREMZ)` e/ou `G70 P Q` (TIPO 0 desbaste, 1 desbaste e acabamento, 2 só acabamento). O perfil é o `LBS SET n` do PERFIL, depois do M30: o tradutor numera o 1º e o último movimento (N80011/N80012...).
- Executor: só para programa MCS (`ParseResult.FromMcs`), o G71/G70 acha o perfil fora do programa em execução e não salta para lá; o perfil sem F é lido em avanço.
- Interno (X0 menor que X1): sobremetal em X para dentro. FERR 1 avisa (desenhado como FERR 0).
- **CYC CALL 23 FURAÇÃO PROFUNDA**: `G00 Z1` + `G74 Z(Z2 − PROF) Q(INCR)` no X atual; volta a Z1. DIAM, V.CORTE e TEMPO não mudam o desenho.
- Faltando X0, Z0, INCR, PERFIL ou TIPO (24) ou Z1, Z2, PROF, INCR (23): aviso e o ciclo não é desenhado.

## Conferido
- 6 testes novos em `Mcs01Tests` (17 no total): passes de 2 mm no raio, nenhum corte além do perfil com sobremetal, acabamento TIPO 1 no perfil exato, TIPO 2 sem desbaste, avisos de PERFIL/INCR/TIPO, furo com bicadas até Z-14 voltando a Z3.
- Suíte do Core: 2598 passaram, 2 pulados (inclui `CamJobGoldenTests`).
- Foto 1280×720 do programa real no fim da simulação (mcs-real-s3.png).

## Decisões pendentes (perguntar ao Igor)
- **SOBREMX**: lido em diâmetro (como o U do Fanuc). Se o MCS usar raio, é uma linha.
- **CYC CALL 23, Z2**: a apostila diz "ponto onde se inicia o furo"; no programa real Z2 = -7 com PROF 7 dá fundo em Z-14. Se Z2 for o fundo, o furo do programa real vai só até Z-7.
- Depois de um ciclo, POS sem F sai em rápido (o ciclo termina em G00).
- O simulador aponta "4 G00 no material" no programa real (linhas 18 e 44...): a 44 é a aproximação do canal em Ø11 dentro do sobremetal deixado pelo TIPO 0 (é do programa). A 18 (saída do desbaste) fica para conferir.

## Testes alterados
- `Mcs01Tests.RealProgramRunsOnLatheWithOnlyTheExpectedWarnings` (criado na S2): de 5 para 3 avisos, porque os ciclos 24 e 23 deixaram de avisar "ainda não é simulado". Mudança que a própria S3 pede; listada para o OK do Igor.

---

# Volta MCS-01 S4: rosca (CYC CALL 33) e canal (CYC CALL 22)

Igor (11/12): "Prossiga"; confirmou que F0 vale até outro F; Z2 do 23 segue a apostila; SOBREMX segue em diâmetro.

## O que mudou
- **CYC CALL 33 ROSCA**: `G00` até o início (X atual se já estiver fora do filete, senão 1 mm no raio além de X1; Z1 + AFAST) + `G76 P(1 + N VAZIO) R(ACABAMEN)` + `G76 X(raiz no fim) Z2 [R cônica] P(PROF) Q(Δd) F(PASSO)`, com Δd calculado para dar exatamente N PASSA passes. PROF negativo = interna. ANG SAI ≠ 0 só informa (saída a 90°).
- **CYC CALL 22 CANAL** (só reto: A1, A2, RI, R1/-B1, R2/-B2 iguais a zero): `G00 X1 Z` + `G75` até Ø X1 − 2A, bicadas de RECUO, pelo centro do bedame; base mais larga que o bedame = vários mergulhos; N CANAIS a cada DIST no sentido −Z. Com ângulo, raio ou chanfro: aviso e o canal não é desenhado.
- Depois de qualquer ciclo (22, 23, 24, 33) o modo de antes volta (F0 rápido ou avanço com o F de antes), numa linha livre do ciclo: o PASSO da rosca não vira avanço.

## Conferido
- 4 testes novos (21 em `Mcs01Tests`): rosca do artigo COBEF (3 passes + acabamento + 1 vazio, raiz Ø10,7), modo e avanço voltam depois do ciclo, canal do programa real (um mergulho em Z-38,5 até Ø10,2), 3 canais a cada 8 mm, canal com ângulo avisa.
- Suíte do Core: 2602 passaram, 2 pulados (inclui `CamJobGoldenTests`). Solução sem aviso.
- Fotos 1280×720: mcs-rosca.png, mcs-real-s4.png (programa real: 0 erros, 2 avisos = os erros de digitação da foto).

## Não deu para conferir
- Ponto de referência do bedame no MCS (centro, canto esquerdo ou direito): desenhado pelo centro.
- CYC CALL 3 (rosca passe a passe), 34 (desbaste transversal), 1 e 4: sem os campos numa fonte confiável; continuam avisando.
- Canal com ângulo, raio ou chanfro; vários canais mais largos que o bedame.

## Testes alterados
- `Mcs01Tests.RealProgramRunsOnLatheWithOnlyTheExpectedWarnings`: de 3 para 2 avisos (o canal 22 passou a ser simulado).
