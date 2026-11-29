# TORNO-FERR-01 — Volta (ferramenta de torno de verdade e cabeçalho)

Ficha G e plano aprovados pelo Igor (29/11, 15:45). Base: `dev` em `cb3027f`. Ramo `ajuste-TORNO-FERR-01`. Quatro commits, um por fatia: F1 (Core: banco, trabalho, escolha, cabeçalho, pacote e corretor), F2 (Core: limpeza do pós), F3 (App: banco e aba Ferramenta), F4 (T1 regravado, roteiro e esta Volta).

## Campos novos e onde aparecem
| Campo | Banco do torno (`.casillas-ferramentas`) | Operação (`.casillas-job`, cópia) | Cabeçalho do programa | Pacote do Code (`.casillas-cam`) |
|---|---|---|---|---|
| Lado (direita/esquerda) | `hand` | `hand` | `DIR` / `ESQ` | `lado` |
| Referência (ponta teórica, centro do raio, aresta da frente, aresta de trás) | `reference` | `reference` | `REF PONTA/CENTRO/FRENTE/TRAS` | `referencia` |
| Código do suporte | `holderCode` | `holderCode` | `SUP <código sem espaços>` | `suporte` |
| Ângulo de posição | `leadAngle` | `leadAngle` | — (só cadastro) | — |
| Corretor (1 a 99; vazio = igual ao T) | `offset` | `offset` | no T: `T0212` / `T2 D12` | `corretor` |
| Tipo, código ISO, raio da ponta, largura, Ø, ângulo da ponta | já existiam no banco | `type`, `isoCode`, `noseRadius`, `insertWidth`, `diameter`, `tipAngle` | tipo, ISO, `R`, `L`, `D`, `A` | `tipo`, `codigoIso`, `raioPonta`, `larguraInserto`, `diametro` (só broca), `anguloPonta` |

- Tudo opcional e vazio ao nascer; chave ausente não grava. Sem versão nova: banco e trabalho antigos abrem e gravam iguais.
- Regras do banco: corretor 1 a 99; ângulo de posição entre 0° e 180°; suporte até 40 letras; referência do bedame = aresta, da pastilha = ponta ou centro; banco da fresa recusa os campos novos.
- Escolher a ferramenta no banco (`ToolBankPick.ApplyLathe`) copia tudo, inclusive os vazios (escolher outra sem raio apaga o raio da anterior). Mudar o banco depois não muda o trabalho; escolher de novo atualiza.
- Cabeçalho e pacote leem a cópia do trabalho, não mais o banco vivo. Trabalho antigo (sem cópia) não ganha linha de ferramenta.
- **Defeito corrigido:** o pacote do torno mandava o raio de canto da fresa (`raioCanto`) no lugar do raio da ponta. Agora vai `raioPonta`, a largura do bedame e o Ø da broca (no `diametro`, só nas brocas).
- **Bruto com posição** (achado 3): `(BRUTO D50 X 90 EM Z1)`, Z da face da barra. O Code lê essa linha sem o pacote e monta a barra Ø50 de Z−89 a Z+1.
- O Code lê do cabeçalho do torno: R, A, L, DIR/ESQ, REF, SUP e o código ISO (além do tipo e do D que já lia).
- **Tela (F3):** Ferramentas → banco de torno → Geometria: Lado e Referência em lista (a referência mostra só as do tipo; ao trocar o tipo, a que não serve volta a ausente), Código do suporte, Ângulo de posição, Posição/corretor e a linha "No programa: T0101" que muda ao digitar. Foto sem tela em 1280×720: cabe sem rolar. Aba Ferramenta da operação: "Do banco: VCMT 160404 · R0,4 · direita · ponta teórica · suporte SVJCR 2525M16 · T0202" (só leitura) ou "Sem dados do banco…".
- **Desenho:** o desenho do banco é genérico (não usa o `LatheToolShape`, que é do simulador). Não serve para mostrar lado nem referência; não criei desenho, como a ficha manda.

## Cabeçalho do T1, antes e depois
Antes:
```
(BRUTO D50 X 90)
(FERRAMENTA T1 DESBASTE-EXTERNO)
(FERRAMENTA T2 DESBASTE-EXTERNO)
(FERRAMENTA T3 BEDAME-EXTERNO)
(FERRAMENTA T4 ROSCA-EXTERNA)
(FERRAMENTA T5 BROCA)
(FERRAMENTA T6 BROCA)
(FERRAMENTA T8 BEDAME-EXTERNO)
(FERRAMENTA T9 BEDAME-EXTERNO)
```
Depois:
```
(BRUTO D50 X 90 EM Z1)
(FERRAMENTA T1 DESBASTE-EXTERNO DCMT11T308 R0.8 DIR REF PONTA SUP SDJCR2525M11)
(FERRAMENTA T2 DESBASTE-EXTERNO VCMT160404 R0.4 DIR REF PONTA SUP SVJCR2525M16)
(FERRAMENTA T3 BEDAME-EXTERNO L3 DIR REF FRENTE SUP MGEHR2525-3)
(FERRAMENTA T4 ROSCA-EXTERNA A60 DIR REF PONTA SUP SER2525M16)
(FERRAMENTA T5 BROCA D6 A90)
(FERRAMENTA T6 BROCA D12 A118)
(FERRAMENTA T8 BEDAME-EXTERNO L3 DIR REF FRENTE SUP MGEHR2525-3)
(FERRAMENTA T9 BEDAME-EXTERNO L3 DIR REF FRENTE SUP MGEHR2525-3)
```
- O tipo sai como está no banco (`DESBASTE-EXTERNO`); o exemplo da ficha com `ACABAMENTO-EXTERNO` não é um tipo do banco.
- A T2 do T1 é VCMT 160404 (a ficha dizia VNMG); mantive o banco da peça.
- As brocas (T5, T6) ficaram sem lado, referência e suporte (não se aplicam; igual ao exemplo da ficha). Corretor vazio em todas.
- `T1.nc`: 186 → 176 linhas (10 rápidos repetidos a menos). O `G1 X10. Z-70.` do sangramento, citado no achado 7, não é parado: desce de Ø10,4 a Ø10 depois do quebra-cavaco. Ficou.

## Limpeza do pós (F2, achado 7, decisão 3)
- Rápido até onde a ferramenta já está e G1 de comprimento zero não saem. O F do G1 que não sai fica para o próximo G1.
- A posição é esquecida depois da troca de ferramenta (o corretor muda a referência) e depois dos ciclos (G71/G70, G76, CYCLE95/97); aí o rápido seguinte sempre sai.
- Linhas removidas do `torno-eixo.nc` (teste mestre), todas rápido repetido; nenhuma outra linha mudou; os outros 7 G-codes não mudaram:
  - linha 28 `G00 X80. Z50.` (antes da troca para a T2, já em Z50 Ø80);
  - linha 34 `G00 X44. Z4.` (repetido no faceamento);
  - linhas 48, 69, 80 e 117 `G00 X80. Z50.` (antes da troca e no fim do programa);
  - linha 87 `G00 X34. Z-20.1` (repetido no canal).

## Testes
- Novos: `TornoFerr01Tests` (17 testes, 23 casos): banco ida e volta e antigo igual; faixas do corretor e do ângulo; referência × tipo; fresa recusa; cópia na escolha (vazio continua vazio); trabalho ida e volta e antigo igual; mudar o banco não muda o trabalho; corretor Fanuc e Siemens; **corretor vazio gera o mesmo programa de hoje**; linhas do cabeçalho (pastilha, broca, bedame); BRUTO com Z e leitura sem pacote; palavras do torno lidas pelo Code; pacote com raio da ponta, largura e Ø da broca; resumo da aba; rápido repetido e G1 parado; F do G1 parado; rápido depois da troca.
- Alterados (autorizados na ficha):
  - `T1.nc`, `T1.casillas-job`, `T1.casillas-ferramentas`: regravados com `T1_REGRAVAR=1` (cabeçalho, barra com posição e limpeza dos rápidos).
  - `T1CodeTests.Code_abre_o_T1_sem_pacote`: Skip tirado; passa e confere a barra (Ø50 × 90, Z−89).
  - `torno-eixo.nc` do teste mestre: só as 7 linhas acima.
  - `Trocar_o_raio_da_ponta_da_T2_muda_so_o_acabamento`: continua em Skip (compensação é da TNR-01).
- Alterados com autorização do Igor nesta sessão (29/11, pergunta na execução; a ficha não os listava):
  - `exemplos/torno` (4 programas: canal de face e sangramento, Fanuc e Siemens): a linha BRUTO ganha `EM Z0` e sai 1 rápido repetido `G00 X80. Z50.` / `G0 X80 Z50` antes do fim em cada um.
  - `LatheT1PrepTests.Bruto_do_trabalho_nao_muda_o_programa_nem_as_operacoes_antigas`: espera `(BRUTO D60 X 200 EM Z3)`.
  - `CodeCam01Tests.Torno_leva_tipo_e_raio_da_ponta_do_banco` → `Torno_leva_tipo_e_raio_da_ponta_da_copia_do_trabalho`: testava o defeito (banco vivo e RC); agora testa a cópia e o R.
- Suíte do Core no portão de cada fatia (F1 e F2: só o T1 vermelho, regravado na F4) e o teste mestre. Portão da F4: **Core 2349 verdes e 3 em Skip** (achados 1, 2 e 5 da T1), teste mestre verde. O App compila.

## Pendências e decisões que tomei
- Trocar o T à mão na operação (sem escolher no banco) mantém a cópia da ferramenta anterior. A ficha não pede tratar; sugiro, numa ficha futura, apagar a cópia quando o T for digitado.
- O ângulo da ponta da rosca (A60) entra no cabeçalho porque está no banco; o Code ainda não usa.
- O `diametro` do pacote agora vale nas brocas do torno: o Code pode passar a usar o Ø da broca na tabela de ferramentas do torno. O simulador do torno (CODE-TORNO-01) não foi mexido.

## O que o Igor confere no .exe
Roteiro `docs/testes/T1-roteiro.md`, parte E (nova): banco da T2, ferramenta nova vazia, corretor 12 → `T0212`, cabeçalho do T1 e sem rápidos repetidos, mudar o banco não muda o trabalho, `T1.nc` sozinho no Code com a barra Ø50 × 90.
