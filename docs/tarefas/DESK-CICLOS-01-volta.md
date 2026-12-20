# Volta DESK-CICLOS-01: gaveta de ciclos do torno Fanuc no Code desktop

Base: `origin/dev` em f627296 · Ramo: `claude/desk-ciclos-01`. O Igor pediu em 20/12: "Quero gaveta a direita, mas somente ciclos. Na code web tem cabeçalho, aproximação e ciclo, muito complicado." Seguiram os 2 prints dele (só layout).

## O que mudou, por fatia
- **S1 Core**:
  - `LatheCycleTemplates.Build(..., cycleOnly: true)` confere só os campos do ciclo e escreve só as linhas dele, sem T, rotação, G00 de aproximação nem recuo. A aproximação lida do programa serve só aos avisos. O padrão (`cycleOnly: false`) é igual ao de antes, então o web não muda.
  - `CycleRead.CycleFirstLine` e `CycleRead.CycleLastLine` dão as linhas só do ciclo.
  - O Build foi dividido em BuildHeader, BuildCycle e BuildRetract, sem mudar a saída.
  - Teste novo: `DeskCiclos01Tests` (4 casos, entre eles o G71 do T1 refeito igual ao original).
- **S2 Gaveta** (`App/Cycles/CycleDrawer.cs`):
  - Título "Assistente de Ciclos · Fanuc" e ✕.
  - Abas e ciclos: Desbaste (G71, G72, G73, G70, G90), Canal (G75), Rosca (G76, G92), Furo (G74), Facear (G94).
  - Desenho do web (`CycleDrawing`, por link). O web ganhou `ShowSetup`, padrão verdadeiro, para o desktop esconder rotação, ferramenta, M8 e recuo.
  - Campos em 2 colunas, com a unidade dentro (P e Q em µm, como o Fanuc).
  - "Código gerado" fixo embaixo com os problemas e avisos, e o botão laranja. Ele fica desligado enquanto falta um campo obrigatório.
- **S3 Ligação ao editor**:
  - Botão "Ciclo" na barra do editor, F9 abre e Esc fecha.
  - Cursor num ciclo: a gaveta mostra os valores lidos com "lido das linhas N–M", e o botão "Atualizar no programa" troca só essas linhas.
  - Fora de um ciclo: abre com o último uso do ciclo (`CycleValues` no config.json); no G70, P e Q vêm do último G71/G72/G73 antes do cursor. "Inserir ciclo no código" põe o bloco depois da linha do cursor.
  - Com Setup aberto, a gaveta não abre, e abrir o Setup fecha a gaveta.
  - Com MCS, Siemens ou máquina de fresa, a gaveta mostra só a frase "A ajuda de ciclos existe por enquanto para torno Fanuc."
- **Correção achada no caminho (DESK-SIM-01)**: clicar numa linha levava a simulação até ela, e a simulação então puxava o cursor para outra linha (no T1: clique na 20, cursor ia para a 23). Agora só play, botões, barra e atalhos fazem a simulação puxar o cursor.

## Conferido (sem tela, 1280×720; fotos em project files `desk-ciclos-01/fotos/`)
- T1, cursor na linha 32: a gaveta abriu no G71 com "lido das linhas 31–32" e o código igual ao programa (foto t1-1).
- U trocado de 2 para 1.5 e Atualizar: a linha 31 virou `G71 U1.5 R0.5`, as linhas 30 e 32 a 33 ficaram iguais e o programa continuou com 203 linhas (foto t1-2).
- Canal G75 com os valores do print do Igor: `G75 R0.5 / G75 X36. Z-58. P1500 Q2000 F0.05` (foto t1-3). Sem o F: "Falta: Avanço F." e botão desligado (foto t1-4).
- Clique na linha 20: o cursor ficou na 20. Play depois disso: o cursor voltou a acompanhar a execução.
- F1 (fresa): só a frase (foto f1-ciclos-fresa).
- Suíte do Core uma vez: 2853 ok, 2 pulados.

## Não deu para conferir
- O .exe no Windows: foco dos campos, rolagem da gaveta com o mouse, F9 e Esc com teclado de verdade.
- O web não foi compilado aqui (precisa do wasm-tools). A mudança nele é uma propriedade nova com padrão igual ao de hoje.

## Testes alterados
Nenhum. Só o teste novo `DeskCiclos01Tests`.

## Decisões pendentes
- Ciclos MCS 500 (`:CYC CALL 24 DLONG`, `LBS SET`), de fresa ou Siemens: só com ficha própria. A de MCS é G, para web e desktop juntos.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
