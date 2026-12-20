# Volta DESK-SIM-01: simulação do desktop por tempo de máquina e cursor leva a simulação

Base: `origin/dev` em d38583a · Ramo: `claude/desk-sim-01` · Igor aprovou a ficha em 20/12 ("Aprovar, só vezes o tempo real").

## O que mudou, por fatia
- **S1 Cursor leva a simulação** (7308e9e): clicar ou andar no editor leva a simulação ao fim daquela linha (mesma regra do web, `LineStep.StepsForLine`; linha sem movimento = passo anterior). Digitar também segue, depois da nova análise. Não segue ao abrir arquivo, com o Setup aberto nem quando o cursor anda porque a simulação está tocando (sem laço).
- **S2 Play no tempo da máquina** (acc6a98): o play anda em segundos de máquina (`MoveTiming` do Core, o mesmo do web) vezes 1×, 2×, 5×, 10×, 20×, 50× ou 100×; padrão 10×. Botões − e + e lista "Vezes o tempo da máquina"; a escolha fica em `config.json` (`SimSpeed`). Saíram "Linha a linha/Contínuo", "linhas/s" e "mm/s".
- **S3 Barra por tempo** (este commit): barra numa linha inteira, medida em tempo de máquina, com "m:ss / total" ao lado; em cima, o trecho de cada ferramenta na cor dela com "T1, T2…" (a marca continua clicável); botões ⇤T e T⇥ (troca de ferramenta anterior/próxima, levam o editor à linha); balão "linha N · T · m:ss" ao passar o mouse na barra; painel "POSIÇÃO · linha N". `ToolMarksStrip` ganhou um 3º parâmetro opcional (o web continua igual, sem trechos).

## Conferido (F1, sem tela, 1280×720; fotos em project files `desk-sim-01/fotos/`)
- Play 10× do início: 0:28 de máquina andou, editor acompanha (foto 1).
- Cursor na linha 1494: simulação foi a 7:45 / 12:29 (foto 2).
- T⇥: 10:37, editor na linha 5536 (T6); ⇤T: 7:44, linha 1490 (T2) (foto 3).
- Balão da barra: "linha 1530 · T2 · 7:47" (foto 4); lista de velocidades com 10× em negrito (foto 5).
- Suíte do Core uma vez no fim: 2849 ok, 2 pulados. Nenhuma mudança no Core.

## Não deu para conferir
- No modo sem tela o relógio do Avalonia não volta a bater depois de Pausar → Executar (o código do Pausar/Executar não mudou); as fotos chamaram o passo do play à mão. Conferir no .exe: Executar, Pausar, Executar de novo.
- O balão sai no canto de cima nas fotos porque não há mouse de verdade; no .exe ele segue o ponteiro.
- 3D no .exe, velocidade real do play no PC, T1 (combinado: fotos só do F1).

## Testes alterados
Nenhum.

## Observações
- `LinePacing` do Core não é mais usado pelo desktop (o web já não usava); fica para limpeza futura.
- O painel POSIÇÃO mostra a última linha terminada e o rodapé a linha em execução (já era assim antes).

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
