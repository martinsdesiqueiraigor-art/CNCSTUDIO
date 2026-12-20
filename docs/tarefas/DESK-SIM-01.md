# Ficha DESK-SIM-01: simulação do .exe por tempo de máquina e seguindo a linha do editor
Tamanho: M · Modelo: Opus
Base: origin/dev em d38583a · Ramo: claude/desk-sim-01 · Ficha mãe: DESK-NOVO-01 (item 3)
Objetivo: a barra da simulação do .exe anda no tempo da máquina, como a do web (SIM-FLUIDO-01), e o cursor do editor leva a simulação à linha (LINHA-SIM-01), no visual das telas 01 e 03 de `desk-telas-02/`.
Ler: `src/CncStudio.App/Graphics/GraphicsPanel.axaml(.cs)`, `src/CncStudio.Web/MainView.SimLoop.cs`, `src/CncStudio.Core/Editing/LineStep.cs`
Pode mexer: `src/CncStudio.App/Graphics/`, `src/CncStudio.App/Controls/ToolMarksStrip.cs`, `src/CncStudio.App/MainWindow*.cs`, `src/CncStudio.App/Settings/AppSettings.cs` (velocidade guardada), testes novos no Core se algo do Core mudar.
Não pode mexer: `src/CncStudio.Web/` (só leitura), simulação do Core (corte, avisos, tempos), arquivos protegidos.
Testes autorizados a mudar: nenhum.

## O que já existe (conferido no código, dev d38583a)
- Core: `MoveTiming` (tempo de máquina de cada movimento, `At(segundos)`), `LineStep.StepsForLine` (passo do fim de uma linha), `PathMarks.ToolChanges`. O web usa os três desde 16–17/12, testado pelo Igor no celular.
- .exe hoje: barra por **número do movimento**; velocidade em "linhas/s" (linha a linha) ou "mm/s" (contínuo); marcas das trocas (`ToolMarksStrip`); cursor do editor só acende a linha no gráfico; painel Posição/Falta já existe.

## Fatias
**S1 Cursor leva a simulação.** Mover o cursor (clique, setas, ◂T/T▸, buscar) leva a simulação ao fim daquela linha, pausada (ciclo = último passe; linha sem movimento = passo anterior), pela mesma regra do web (`LineStep`). Com play rodando, continua dali. Ao abrir o programa e com o Setup aberto, não segue.

**S2 Play no tempo da máquina.** Velocidade em múltiplos do tempo real: 1×, 2×, 5×, 10×, 20×, 50×, 100× (padrão 10×, guardado nas configurações), com − / + e a lista. Sai o "linhas/s · mm/s" e o combo "Linha a linha / Contínuo"; os botões de passo (linha, passe) continuam. Saltos (início, fim, soltar a barra) vão direto, sem animar.

**S3 Barra por tempo.** A barra mede segundos de máquina: "8:52 / 12:29" ao lado; trechos coloridos pela cor de cada ferramenta (a mesma da legenda) com "T1, T2…" em cima; botões ⇤T e T⇥ (troca anterior/próxima); balão com "linha N · m:ss" ao arrastar ou passar o mouse. O painel de posição ganha o título "POSIÇÃO · linha N".

**S4 F1/T1, fotos e Volta.** F1 e T1: play 10×, ir ao fim, arrastar, cursor em linhas de corte, de troca e sem movimento. Fotos 1280×720 e 1920×1080; Volta.

## Pronto quando (o Igor no .exe)
1. Clicar numa linha do F1 leva a ferramenta àquele ponto, sem apertar play.
2. O play a 10× do F1 leva perto de 1min15s (12:29 ÷ 10); a barra mostra o tempo e as cores das ferramentas.
3. ⇤T/T⇥ pulam de troca em troca; arrastar a barra mostra a linha.

## Decisões para o Igor
- **Recomendado:** a velocidade vira só "vezes o tempo real", como no web (sai linhas/s e mm/s). Alternativa: manter "linha a linha" como uma opção a mais na lista.
- Fora desta ficha: "2D + 3D" e os botões soltos do gráfico (Medir, Cotas, Cores) da tela 01, que ficam para uma ficha do gráfico se ele quiser.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 e T1 no fim.
- Volta em `docs/tarefas/DESK-SIM-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
