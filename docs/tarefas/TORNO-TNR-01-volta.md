# TORNO-TNR-01 — Volta (compensação do raio da ponta no torno)

Ficha G e plano aprovados pelo Igor (29/11, 17:00). Base: `dev` em `bae607e`. Ramo `ajuste-TORNO-TNR-01`. Quatro commits, um por fatia: F1 (deslocamento do perfil), F2 (operação, arquivo e pós), F3 (tela), F4 (T1, roteiro e esta Volta). Referência: Fusion/Mastercam/BobCAD e as telas `Torno-Passes-Sequencia` e `Torno-Operacao` do quadro.

## O que mudou
- **No computador** (`LatheNoseCompensation`): o centro do raio anda a R do perfil, do lado de fora do material; cantos convexos com arco de raio R, côncavos no encontro; a primeira e a última reta se prolongam por R. O programa leva a referência da cópia da ferramenta:
  - ponta teórica: o centro deslocado de R para a placa e de R para o material no raio (quadrante 3 externo, 2 interno);
  - centro do raio: o próprio centro.
  - Cilindros e faces ficam no mesmo X/Z do desenho; cone e arco mudam.
  - Erros com motivo: arco côncavo menor que o raio da ponta ("A pastilha não entra no arco R2 do perfil com raio da ponta R2,5"), trecho comido, percurso que volta em Z, referência de bedame.
  - Sem raio ou referência na cópia da ferramenta: a operação não gera ("Falta o raio da ponta ou a referência da ferramenta…").
- **No comando:** o perfil da peça como está e G42 (externo) / G41 (interno) só no acabamento:
  - Fanuc: `G42` antes do `G70` e `G40` depois; só acabamento: `G42` antes do perfil e `G40` depois; o desbaste (`G71`) sem compensação;
  - Siemens: `CYCLE95` só desbaste (VARI 1/3), `G42`, `CYCLE95` só acabamento (VARI 5/7), `G40`;
  - cabeçalho: `(T2 COMPENSACAO NO COMANDO: R0.4 NO CORRETOR, PONTA 3)` (sem raio na cópia: "RAIO NO CORRETOR").
- **Nenhuma:** o programa de antes; o aviso "Sem compensação do raio da ponta: cone e arco saem fora da medida no valor do raio." só quando o perfil tem cone ou arco.
- Ferramenta esquerda com compensação: aviso "confira o lado".
- **Arquivo:** chave `compensation` em `turning` (`computador`/`comando`), só quando há compensação. Arquivo antigo sem a chave = "Nenhuma" e gera igual: o teste mestre (`torno-eixo.nc`) e os exemplos do torno não mudaram.
- **Operação nova da tela** (`NewBlank`): nasce "No computador". O `NewOperation` antigo (valores de fábrica, usado em testes) continua "Nenhuma".
- **Tela (F3):**
  - aba Estratégia do torneamento: seção "Compensação do raio da ponta" no alto, três botões (No computador · No comando · Nenhuma; o escolhido em laranja) e a ajuda, como na `Torno-Passes-Sequencia`;
  - linha "Info:" sob o desenho, como na `Torno-Operacao`: "compensação no computador R0,4 (ponta teórica)", "compensação no comando (G42, R0,4 no corretor, só no acabamento)" ou "sem compensação do raio da ponta: cone e arco fora da medida" (amarela);
  - foto sem tela em 1280×720: cabe sem rolar (o rótulo "No computador" cortava; os botões ficaram com menos recuo interno).
- `Contour.cs`: três ajudantes do deslocamento (`OffsetSegment`, `IntersectNear`, `ClosestOnSegment`) passaram de `private` a `internal` para o torno usar; comportamento igual.

## T1
- Operações 2 (desbaste T1, R0,8) e 3 (acabamento T2, R0,4): "No computador", ponta teórica. As outras não mudam.
- `T1.nc`: 176 → 182 linhas; só os blocos do desbaste e do acabamento mudaram. Acabamento, antes e depois:

| Trecho | Antes (sem compensação) | Depois (R0,4, ponta teórica) |
|---|---|---|
| entrada | `G00 X28.` / `G01 Z0.` | `G00 X27.2` / `G01 Z0.166` |
| chanfro | `G01 X30. Z-1.` | `G01 X29.766 Z-1.117` + `G03 X30. Z-1.4 I-0.283 K-0.283` |
| Ø30 | `G01 X30. Z-23.` | `G01 X30. Z-23.4` |
| arco R2 do ombro | `G02 X34. Z-25. I2. K0.` | `G02 X33.2 Z-25. I1.6 K0.` |
| face do ombro | `G01 X40. Z-25.` | `G01 X39.2 Z-25.` + `G03 X40. Z-25.4 I0. K-0.4` |
| Ø40 | `G01 X40. Z-45.` | `G01 X40. Z-45.341` |
| cone | `G01 X46. Z-55.` | `G01 X45.966 Z-55.285` + `G03 X46. Z-55.4 I-0.383 K-0.115` |
| Ø46 | `G01 X46. Z-70.` | `G01 X46. Z-70.8` (reta final prolongada por R) |

- No desbaste (R0,8) o arco sai `I1.2` e o ciclo vai de `N100` a `N112`.
- A reta final passa 0,8 (acabamento) e 1,6 (desbaste) além de Z−70, no Ø46: é o prolongamento por R para a pastilha sair inteira; a peça é sangrada em Z−70.

## Testes
- Novos: `TornoTnr01Tests` (16 testes, 17 casos):
  - geometria: o centro anda a R do perfil da T1 com R0,4 e R0,8; a ponta teórica mantém Ø30, Ø40, Ø46 e a face e muda o cone; interno; R0; arco côncavo menor que R dá erro; referência de bedame recusada;
  - operação e pós: computador no ciclo, sem raio não gera, comando Fanuc (G42 só no acabamento, linha do corretor), G70 entre G42 e G40 e G41 no interno, comando Siemens, nenhuma com aviso só com cone/arco, ferramenta esquerda avisa, arquivo (grava, antigo abre nenhuma, valor ruim recusado), operação nova da tela nasce no computador, linha Info.
- Alterados (autorizados na ficha):
  - `T1.nc`, `T1.casillas-job`: regravados com `T1_REGRAVAR=1`.
  - `T1EditTests.Trocar_o_raio_da_ponta_da_T2_muda_so_o_acabamento`: Skip tirado; passa. O corpo ganhou uma linha: escolher a T2 de novo no acabamento depois de mudar o banco (desde a TORNO-FERR-01 a operação guarda uma cópia; mudar só o banco não muda o trabalho).
  - `T1CodeTests.Code_simula_o_T1_ate_o_fim_e_a_barra_fica_com_os_diametros_da_peca`: tolerância do cone 0,4 → 0,6. O cone simulado em Z−50 era Ø42,73 e agora é Ø42,53: o simulador corta só pela ponta programada (achado 1), e a ponta teórica no cone fica dentro do perfil. Ø40, Ø46, canal, furo e rosca iguais.
- Teste mestre e exemplos do torno: sem mudança.
- Portões: F1 e F2 com a suíte do Core (2366 e 2376 verdes); F3 com a classe da área e o teste mestre; F4: **Core 2377 verdes e 2 em Skip** (achados 1 e 5 da T1), teste mestre verde. O App compila.

## O que o Igor confere no .exe
Roteiro `docs/testes/T1-roteiro.md`, parte F (nova): a seção e a linha Info na operação 3; o acabamento deslocado (arco `I1.6`, cone `X45.966`); "No comando" com G42/G40 e a linha do corretor; "Nenhuma" com o aviso amarelo; trocar o raio da T2 e escolher de novo muda só o acabamento; operação nova nasce no computador.

## Riscos e pendências
- Nada rodado em máquina. Antes da primeira peça: conferir no comando a direção da ponta (3 no externo) e, no "No comando", o raio no corretor.
- O simulador do Code ainda corta só pela ponta (CODE-TORNO-01): com a compensação, o cone e o arco simulados ficam menores que a peça real.
- Ferramenta esquerda só avisa; o percurso sempre vai rumo à placa (o sentido de corte por operação é da PERFIL-01).
