# Volta TORNO-RAIO-PONTA-01: o raio da ponta não corta além do ponto em Z

Ficha: docs/tarefas/TORNO-RAIO-PONTA-01.md. O Igor escolheu fazer S1 e S3 (20/12). O S2, raio na ponta da pastilha simulada, fica para depois.

## O que mudou
- **S1** (`TurningSimulator.CutPiece`, `LatheToolShape.CutSpec.TipOnly`): no torneamento, a faixa reta que era carimbada em cada ponto ia de Z−r até Z+r, com r = raio da ponta. Ela passa a ser só a ponta teórica: meia fatia, do ponto programado para +Z. A varredura da pastilha cadastrada (CODE-TORNO-01) continua cortando o resto. `TipOnly` é calculado (não é bedame, bedame de face nem rosca), então a igualdade do `CutSpec` não muda e nenhum teste existente mudou. O bedame, o bedame de face e a rosca ficam como estavam.
- **S3** (`TornoRaioPonta01Tests`): um ressalto em Z−20 com R0,2 e com R1,6, com e sem pastilha. O bruto em Z−20,3 fica intacto e em Z−19,7 fica no Ø30. Com R0,2 e com R1,6 a peça sai igual, fatia por fatia.

## Diferença da ficha
- A ficha dizia "com pastilha cadastrada, não carimbar". Na prática, só a varredura deixava a T1 até 0,055 mm diferente nos chanfros, por causa da discretização, e isso quebrava `CodeTorno01Tests.T1_pela_pastilha_fica_igual_a_de_hoje`. Por isso o carimbo da ponta, que é estreito, continua junto com a varredura. O resultado é o mesmo: nada passa do ponto programado.

## O que foi conferido
- Suíte do Core: 2877 testes verdes, 2 pulados, com os 8 G-codes de referência. Build do Release sem erro.
- O G-code não mudou (só a simulação mudou).

## O que não deu para conferir
- O programa dos prints do Igor no celular (web) e no .exe: conferir na prévia do dev.
- Sem cadastro de ferramenta, um mergulho só em X agora abre um canal estreito (a ponta), e não mais 2×0,4 mm.

## Testes alterados
Nenhum.

## Decisões pendentes
- S2 (raio na ponta da pastilha simulada, que mostra o resto no canto interno sem G42): ficha futura, se o Igor quiser.
