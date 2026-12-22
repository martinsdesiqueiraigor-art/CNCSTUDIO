# Code web

**O que é:** editor e simulador de programas CNC no navegador, no PC e no celular. Pode ser instalado como app (PWA).
**Onde roda:** https://code.casillas.com.br (publicado pela `main`). O programa fica no aparelho e não vai para nenhum servidor.

## Pronto
- **Editar:** cores por movimento, busca e troca, ir para linha, troca de ferramenta anterior e próxima, renumerar, formatar, marcas de erro e aviso na margem, tamanho da fonte.
- **Telas:** Arquivo, Editar, Dividida, Simular e Config., iguais no celular e no PC. A última tela volta ao abrir.
- **Simulação 2D e 3D** com remoção de material, fresa e torno, pelo tempo de máquina (1× a 100×), com barra, marcas de ferramenta e saltos.
- **Avisos da simulação:** G00 no material; no torno, também suporte e aresta de trás da pastilha.
- **Setup de Usinagem:** bruto, zero, fixação e ferramentas desenhadas; pastilha por listas ISO; suporte de rosca do catálogo; grava bruto e ferramentas no cabeçalho do programa.
- **Ajuda de ciclos** do torno Fanuc: G70 a G76, G90, G92 e G94, com desenho, leitura do programa e atualização.
- **Estatísticas, folha de setup (PDF), comparar programas, biblioteca de arquivos e exemplos**, incluindo as peças de teste F1 e T1.
- **Máquina:** envio e recepção pela RS-232, ver [dnc.md](dnc.md).
- **Conta:** a mesma da plataforma, com teste de 30 dias. Sem conta dá para abrir e editar.

## Controles
Fanuc, Siemens e **MCS série 500** (torno). O controle vem da extensão e do texto do programa e pode ser trocado à mão.

## O que o simulador entende (vale para a web e para o desktop)
**Fresa e geral**
- Movimento: G00, G01, G02, G03 nos planos G17/G18/G19, por centro (I/J/K) ou raio (R no Fanuc, CR= no Siemens).
- Modos: G90/G91, G20/G21 (G70/G71 no Siemens), G54 a G59 no Fanuc. No Siemens, G500, TRANS/ATRANS, e G58/G59 como deslocamento programável.
- Furação Fanuc: G73, G81 a G86 e G89, com G98/G99, Q e repetição K. O G84 e o G85 seguem o ciclo; o G86 é desenhado como furo direto.
- Furação Siemens: CYCLE81, CYCLE82 e CYCLE83, inclusive com MCALL.
- Compensação G41/G42 com o diâmetro da ferramenta; cantos `,R` e `,C` no Fanuc, RND e CHR no Siemens.
- G04 conta no tempo. G28, G30 e G53 não têm movimento desenhado.
- Número sem ponto no Fanuc (`X10`): 10 mm por padrão; pode ser 0,010 mm.

**Torno**
- X em diâmetro (DIAMON/DIAMOF no Siemens), U/W, G96/G97, limite G50 S e LIMS=, avanço por rotação ou por minuto.
- Fanuc: G70 a G76, G90, G92, G94 e G32. Siemens: CYCLE95, CYCLE97 e G33.
- MCS: POS, POL, RND, CHF, LBS/LBR e CYC CALL 22 (canal reto), 23 (furo), 24 (desbaste) e 33 (rosca). Os ciclos 1, 3, 4 e 34 avisam e não são desenhados.

**Programação paramétrica**
- Fanuc Macro B: variáveis #1 a #999, contas e funções, IF, WHILE, GOTO, M98/M99, G65 e alarme #3000.
- Siemens: parâmetros R, DEF, IF, WHILE, FOR, LOOP, REPEAT, saltos com rótulo, subprograma por nome e MSG.
- Laço infinito e chamada aninhada demais param a simulação com erro na linha.

## Limites
- Simulação é verificação, nunca garantia: fixação e colisão não são garantidas.
- No torno, a pastilha corta pela forma quando a ferramenta está cadastrada ou vem no cabeçalho. Sem isso, o corte é só pela ponta.
- A rosca no 3D aparece em anéis, sem a hélice.
- Tempo estimado sem aceleração da máquina.
- Aba aberta durante uma publicação pode misturar versão velha e nova: recarregar a página.

## Falta conferir
- Cadastro, teclado e toque em mais celulares.
- MCS: referência do bedame no canal (hoje desenhado pelo centro).

## Próximos passos
Nenhuma ficha aprovada. Ideias registradas: raio na ponta da pastilha simulada (S2 da TORNO-RAIO-PONTA-01) e funções NC novas (CODE-NC-01).

## Código
`src/CncStudio.Web` (Avalonia no navegador, 3D em `wwwroot/scene3d.js`) sobre `src/CncStudio.Core`. Compilar: ver o [README](../../README.md).
