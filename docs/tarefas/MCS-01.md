# Ficha MCS-01: Code reconhece e simula programa de torno MCS série 500 (rascunho v3)
Tamanho: G (muda simulação de G-code; regra do modelo) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 924b434 · Ramo: ajuste-MCS-01
Objetivo: abrir um programa de torno MCS série 500 no Code e ver o perfil e os ciclos 22/23/24/33 desenhados, como já acontece com Fanuc e Siemens.
Ler: @src/CncStudio.Core/Dialects/Dialect.cs, @src/CncStudio.Core/Execution/MachineExecutor.Lathe.cs, @src/CncStudio.Core/Execution/MachineExecutor.SiemensLathe.cs
Pode mexer: src/CncStudio.Core (Dialects, Lexing, Parsing, Execution), tests/CncStudio.Core.Tests (testes novos), seleção de dialeto no Code (desktop e web)
Não pode mexer: ciclos Fanuc/Siemens, os 8 G-codes de referência, T1/F1
Testes autorizados a mudar: nenhum

## Formato em texto (achado na internet)
Fonte: Gonçalves et al., "aplicativo CAD/CAM para o comando MCS", 7º COBEF 2013 (abcm.org.br/anais/cobef/2013/PDFS/COBEF2013-0231.pdf), que traz um programa MCS 500 completo (peça Ø25,4×40) e uma tabela ISO × MCS.
- Cabeçalho `%0.103`; bloco `:0009.` + instrução; linhas de parâmetro do ciclo vêm indentadas abaixo.
- `CYC CALL 0` inicia o programa; `CYC CALL 2 M 59 S 2500` / `T 5 D 5` = cabeçalho (M, S, T, D).
- Movimento: `POS L X A 30.000 Z A 50.000 F 0 M 13`. A = absoluto, I = incremental, `F 0` = rápido (G00), F>0 = avanço. X em diâmetro (pelos valores).
- Arco: `POS C X A .. Z A .. R ..` (sentido ainda não confirmado; aparece `POL` antes).
- Perfil: `LBS SET 1` … `POS X A 8.500` … `RND 2.500` … `LBS SET 0` (é o PERFIL 1 do CYC CALL 24).
- Ciclos com parâmetros nomeados, ex.: `CYC CALL 24 DLONG` / `X0 25 Z0 0` / `X1 12.5 Z1 -40` / `INCR 1.5 PERFIL 1` / `SOBREMX 0.2 SOBREMZ 0.1` / `TIPO 1 FERR 0`.
- Aceita espaço entre letra e valor (`M 59`, `Z A - 13.000`) e sem espaço (`M3`). O comando aceita ISO misturado no mesmo programa.
- Tabela do Igor (10/12): `POS` = um eixo (F0 rápido); `POS L` = X e Z juntos em reta; `POL` = centro do arco; `POS C H` / `POS C AH` = arco horário / anti-horário até o X Z final; `RND` = raio de canto; `CHF` = chanfro automático; `LBS ST n` (ou `LBS SET n`) abre sub-rotina/perfil, `LBS ST 0` fecha; `LBC CL` / `LBR CALL` chama sub-rotina (REP = repetições); `CYC CALL` (ou `CYC CL`).
- Ciclos: 0 reset, 1 espera, 2 M/T/D/S, 3 rosca passe a passe, 4 zero peça, 22 canal, 23 furação profunda, 24 desbaste longitudinal, 33 rosca automática, 34 desbaste transversal.
- Ainda sem certeza: comentário e a sintaxe exata de LBC/LBR CALL com REP e do CYC CALL 3/4/34 (campos). Bloco não entendido = aviso "não suportado", nunca suposição.

## O que a apostila já define (fonte: "Apostila comando MCS série 500", RG Assessoria)
- Torno X (diâmetro) e Z; ferramenta por T e corretor D (ex.: T1 D1); CYC CALL 2 = cabeçalho de ferramenta (S, T, D).
- CYC CALL 24 DLONG (desbaste longitudinal): X0 Z0 (início), X1 Z1 (menor Ø e menor Z), INCR (prof. no raio), PERFIL (nº do Label do perfil acabado), SOBREMX, SOBREMZ, TIPO (0 desbaste, 1 desbaste+acabamento, 2 só acabamento), FERR (0 lado +X, 1 lado −X).
- CYC CALL 33 ROSCA: X1 Z1, X2 Z2, AFAST, PASSO, PROF (+ externa, − interna), ACABAMEN, TIPO (0 entrada 90°, 1 lateral), ANG.FERR (metade), N.PASSA, N.VAZIO, ANG.SAI (0 90°, 1 45°, 2 60°), FERR.
- CYC CALL 23 FURAÇÃO PROFUNDA: Z1 (aproximação), Z2 (início do furo), PROF, INCR (bicada), DIAM, V.CORTE, TEMPO.
- CYC CALL 22 CANAL: X1 (Ø externo), Z1 (centro da base), A (altura), RECUO, B (largura da base), A1/A2 (ângulos das faces), RI (raio interno), R1/-B1 e R2/-B2 (raio ou chanfro nas bordas), W (largura do bedame), FERR, NCANAIS, DIST.
- Códigos M próprios: M13/M14/M15 (giro+refrigeração), M58 Vcc / M59 rpm direta, M90 cancela, M91 compensação à direita, M92 à esquerda (no lugar de G40/G41/G42), M46/M47 placa, M40/M41 contraponto, M37–M39 gamas, M97 parada precisa.

## Fatias
S1 Dialeto MCS: Dialect.Mcs, escolha manual no Code + detecção por "CYC CALL"/":NNNN."; leitura de bloco numerado, parâmetros nomeados em várias linhas, ISO misturado.
S2 Movimentos e M próprios: POS (A/I, F 0 = rápido), POS C (arco), LBS SET/RND, T/D, M58/M59 (Vcc), M91/M92/M90 (compensação de raio), M13–M15.
S3 CYC CALL 24 (desbaste pelo Label do perfil, TIPO 0/1/2), 34 (desbaste transversal), 23 (furação profunda), 1 (espera), 4 (zero peça), LBC/LBR CALL (sub-rotina).
S4 CYC CALL 33 e 3 (rosca) e 22 (canal com ângulos, raios/chanfros, vários canais).
S5 Testes: o programa do artigo COBEF 2013 (Ø25,4×40, desbaste+canal+rosca) e os 3 exemplos da apostila (brutos Ø88,9×106, Ø95×112, Ø106×100) viram casos de teste com o perfil conferido contra o desenho.

Pronto quando (o Igor no Code/web):
1. Abre o programa MCS real e o Code mostra "MCS" como dialeto, sem erro de sintaxe.
2. O exemplo 1 da apostila desenha o perfil Ø84/Ø58/Ø36, R5, R3, chanfro 4×15°.
3. Rosca, canal e furo aparecem no 2D e no 3D do torno.

## Como trabalhar
(as linhas padrão do _MODELO.md entram aqui quando a ficha for aprovada)

## Cuidado com fonte (10/12)
O exemplo "PECA_EXEMPLO" (BEGIN PGM / CYC DEF 24.0 ... / XA ZA) que Igor colou parece gerado por IA de busca (termina com "Use o código com cuidado"). Ele mistura sintaxe Heidenhain (BEGIN PGM, CYC DEF n.m) e contradiz a apostila e o COBEF 2013 (CYC CALL 24 DLONG com X0 Z0 X1 Z1 INCR PERFIL SOBREMX SOBREMZ TIPO FERR; `X A 15.000` com espaço). Não vira teste de referência. Referência = apostila + listagem do COBEF; o resto só com programa de máquina real.
- 2º exemplo do Igor (INT_CHF_RND_510, ISO + nativo): parte ISO plausível (o COBEF confirma ISO misturado), mas "G71 = mm, G20 = diâmetro" e o G83 com Q não têm fonte; parte nativa repete o formato CYC DEF 24.n (mesma origem do 1º exemplo). Proposta: ISO no MCS = leitor Fanuc de torno já existente; diferenças só com fonte (manual/máquina).

## Programa real (foto do Igor, 10/12) = referência principal
Foto em mcs-01/programa-real-mcs.jpg, transcrição em mcs-01/programa-real-mcs.txt (peça pequena: Ø até 12, Z-40; desbaste 24, furo 23, canal 22, perfil LBS SET 1 com arco).
- Todo bloco começa com `:`; linhas de parâmetro do ciclo sem `:`, em pares "NOME valor".
- ISO no meio: `:G54`, `:G20 G71 G90 G95`, `:G42`/`:G40`, `:T1 D1`, `:F0.2` em bloco próprio (avanço modal).
- `POS L XA 19 ZA 1 F0 M03`; também `POS L Z0`, `POS L X-1`, `POS L Z 1 F0` (sem A = ? absoluto pelo contexto; a conferir).
- Arco: `:POL XA 22.19 ZA -25.94` (centro) e `:POS CH XA 9.80 ZA -31.00` (CH = circular horário; AH esperado anti-horário).
- `CYC CALL 2 M58 S150` = Vcc 150 m/min; `M59 S2500` = limite de rpm. Perfil depois do M30.
- Erros de digitação reais na foto: `FO` (letra O) e `POS L XA 12.000 ZA` sem valor: o Code deve avisar, não parar.
- G20 G71 juntos no cabeçalho: o significado (mm/diâmetro) ainda sem fonte; tratar como mm + X em diâmetro (o que os valores mostram) e sem aviso.
