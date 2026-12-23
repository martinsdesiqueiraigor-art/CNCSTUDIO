<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyo3iWEFPFRURBbJTgb4B4jTo)_

# DESK-INICIO-01: a simulação do Code no desktop começa no primeiro ponto do programa

Pedido do Igor em 23/12, sem ficha: "Notei que no code torno a ferramenta começa a simulação em x0 e z0".

## O que mudou
- O Code do desktop supunha a ferramenta em X0 Z0 antes do primeiro movimento; no torno, esse é o centro da face. Agora ela começa no primeiro ponto que o programa manda, como já era na web (`MachineSettings.StartUnknown`, SIM-INICIO-01).
- Vale para torno e fresa, na simulação, nas estatísticas e na folha de setup. A opção é ligada só em `MachineForProgram` (`MainWindow.CamHandoff.cs`); o padrão do Core não mudou. O G-code não muda.

## Conferido
- 113 programas (exemplos, F1, T1 e `T1-assist.nc`), com e sem a opção: mesmos avisos, mesmas colisões e mesmo número de movimentos; no torno, mesmo volume final.
- T1 e `T1-assist.nc` começam em X80 Z50; `EXEMPLO.nc` (fresa) começa em X-8 Y4.
- Tempo estimado: cai até 0,4 s no torno, porque sai o rápido que vinha do zero.
- No desktop sem tela (Linux): posição inicial na tela e os passos do play, no torno e na fresa.
- 104 testes da área e os 8 G-codes de referência passaram. O Core não mudou, por isso a suíte inteira não foi rodada.

## Testes alterados
Nenhum. Não há teste novo: a opção já tem os seus em `StartUnknownTests`, e o App não tem projeto de teste.

## Não conferido
- O .exe no Windows, o 3D e o botão Play com conta. Sem conta o app só mostra, então o passo do play foi chamado por dentro.

## Limite
- Eixo que o primeiro bloco não diz continua em 0 até o programa dizer. Exemplo: `G00 X-8. Y4.` na fresa começa em Z0. É igual na web.
