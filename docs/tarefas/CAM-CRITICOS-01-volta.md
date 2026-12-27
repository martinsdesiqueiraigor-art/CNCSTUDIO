<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoCavAwFoxHQbq9Rzh8L7oin)_

## CAM-CRITICOS-01: relatório
Corrige os defeitos 1, 4 e 5 da auditoria (`docs/auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md`). Base: `dev` em b32d764. Os defeitos 2, 3, 6 e 7 não foram autorizados e ficaram de fora.

**Feito, um commit por defeito:**
- **Defeito 4 (A4), rotação no torno.** A operação seguinte da mesma ferramenta recebe a Vc e o limite dela: `G50 S1200` e `G96 S90` no Fanuc, `G96 S90 M3 LIMS=1200` no Siemens. Valores iguais não se repetem.
- **Defeito 1 (A1 e A7), arco que virava volta inteira.** Duas defesas:
  - no deslocamento do contorno e na compensação da ponta do torno, trechos quase tangentes (vão de até 0,001 mm) são emendados, sem arco no meio;
  - no pós, cada arco é conferido já arredondado. Se o comando leria uma volta que não existe, sai como reta. Volta inteira de verdade continua saindo.
  - Com isso, o desenho que era recusado com "O deslocamento não cabe neste contorno" (cantos redondos girados 17°, e 30° por fora) passa a gerar.
- **Defeito 5 (B1, B2, B3, C1, D4), G00 no material.** A descida depois de G28, G30 ou G53 continua sem desenho, porque começa numa altura desconhecida, mas o ponto de chegada agora é conferido. O primeiro movimento do programa também. O aviso aponta a linha da descida. Vale para o Validar do CAM, o Code desktop e o Code web.
  - Ciclo de furação que vem direto depois do G28: o furo sumia da simulação; agora aparece.

**Alarme falso:** a chegada só é conferida quando o programa já deu X, Y e Z absolutos. Simulados antes e depois os 146 programas do repositório que têm movimento: só 4 mudaram, todos arquivos de teste do Otimizador que já acusavam as linhas 6 e 8 e agora acusam também a linha 4.

**Testes:**
- Suíte do Core no código final: 3626 aprovados, 2 ignorados que já eram (peça T1), nenhum reprovado. Teste mestre (8 G-codes) verde.
- Novos: `CamCriticos01ArcoTests`, `CamCriticos01RotacaoTests` e `CamCriticos01RapidoTests` (53 casos). Rodados no `dev` sem a correção, 40 reprovaram (o caso do pós com arco minúsculo entrou depois e não foi rodado lá).
- Testes alterados: nenhum. Programas de referência alterados: nenhum.
- App e Web compilam.

**Limitações e pendências:**
- Não testado: `.exe` do Windows, tela (nem sem janela) e máquina real.
- Peça girada (4º eixo) continua sem conferência de G00: o Validar diz "não conferido", como antes.
- Programa sem G28 que dá X Y numa linha e o Z na seguinte: a primeira descida ainda parte de Z0 suposto. Com o topo do bruto acima de Z0, pode escapar. Os programas do CAM começam com G28 ou G53 e não caem nisso.
- Rápido logo depois de `G28 X0 Y0`, sem novo X Y no programa, ainda é simulado a partir da última posição conhecida, como antes.

**Como validar no `.exe`:**
1. Retângulo com cantos R7,35 girado 30° (DXF), fresa Ø10, contorno por dentro e bolsão: sem círculo para fora da parede.
2. Torno, duas operações com a mesma ferramenta, Vc 250 / limite 3000 e depois 90 / 1200: os dois limites aparecem no programa.
3. Bruto com topo em Z+5, um furo, aproximação em Z2: o Validar mostra o aviso grave de G00 no material. Com o topo em Z0, continua "nenhum".

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw9tSQAQHvN7Thnpa1
