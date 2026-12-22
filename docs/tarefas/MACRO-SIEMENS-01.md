# Ficha MACRO-SIEMENS-01: Macro gera também em Siemens
Tamanho: G (saída de G-code) · Situação: aprovada pelo Igor em 22/12 (ficha e tela); executada, ver a Volta
Base: origin/dev em 860d393 · Ramo: `claude/project-thread-3eejz2`
Objetivo: os geradores do módulo Macro, hoje só Fanuc, saem também em Siemens, na web e no desktop.
Ler: @docs/produtos/macro.md · @src/CncStudio.Core/Generators/ProgramGenerator.cs · @src/CncStudio.Web/wwwroot/generators-ui.js
Pode mexer: `src/CncStudio.Core/Generators/`, `MainView.Generators.cs`, `generators-ui.js`, `Modules/MacroView`, `docs/produtos/macro.md`, testes novos.
Não pode mexer: pós do CAM, simulador, macros Fanuc em `samples/macros/geradores/`.
Testes autorizados a mudar: nenhum.

## Como está (conferido no dev)
- São 9 geradores de fresa. Todos escrevem "Programa pronto"; 8 também escrevem "G65 + macro" (o de texto não).
- O cabeçalho, os números com ponto, os comentários e a chamada G65 são Fanuc fixo no Core. O arquivo abre como `.nc`.
- O simulador já entende o Siemens necessário. Foram rodados nele protótipos escritos à mão:
  - furação em círculo com parâmetros R, laço e `MCALL CYCLE83`: 6 furos, fundo Z-12;
  - bolsão retangular com parâmetros R: as mesmas 33 posições do gerador Fanuc;
  - dado inválido (diâmetro 0): o programa para e não gera movimento;
  - volta helicoidal com `G3 ... I J Z`.

## Como fica
- **Controle:** Fanuc | Siemens, com o último uso lembrado. Quem nunca escolheu continua em Fanuc.
- **Saída no Siemens:**
  - "Programa pronto": cada posição e passe escritos, com CYCLE81/CYCLE83 na furação.
  - "Com parâmetros R": os dados ficam em R1, R2… no começo e o programa calcula com `IF`/`GOTOF`/`GOTOB`. É o equivalente do G65, em um arquivo só, sem subprograma. O texto continua só em "Programa pronto".
- **Arquivo:** `.mpf`, que o Code já abre como Siemens.
- **Cabeçalho:** `G71 G17 G40 G90 G94`, `G54`, `T`, `M6`, `D1`, `S M3`; comentário com `;` e sem acento.
- **Dado inválido no comando:** mensagem `PARAMETRO INVALIDO` e parada, antes de qualquer movimento.
- Referência de tela e programa de exemplo: arquivos do projeto `macro-siemens-01/`.

## Fatias
- **S1 Core, programa pronto:** um escritor por controle (cabeçalho, número, ciclo, rodapé) para os 9 geradores. Teste: o Fanuc sai idêntico ao de hoje; o Siemens faz os mesmos cortes no simulador, sem erro.
- **S2 Core, parâmetros R:** os 8 geradores. Teste: mesmos cortes do programa pronto; dado inválido não move.
- **S3 Telas:** escolha do controle na web e no desktop (ao lado de "Saída"), nome `.mpf`, textos de ajuda e `docs/produtos/macro.md`. Fotos em 1280×720.

## Pronto quando (o Igor)
1. Escolho Siemens em cada gerador, abro no editor e simulo sem erro.
2. Em "Com parâmetros R", mudo um R no programa e a simulação acompanha.
3. Em Fanuc, o programa sai como antes.

## Decisões técnicas
- `GOTOF`/`GOTOB` com rótulo em vez de `WHILE`, para não depender do modelo do comando.
- Só DP nos ciclos (sem DPR), para não haver duas profundidades informadas.
- `D1`, porque no Siemens o D é a aresta da ferramenta.

## Riscos e o que falta conferir
- Modelo do comando (808D, 802D, 828D, 840D): falta o Igor dizer. Não consegui conferir no manual a sintaxe dos ciclos e do `MSG`; conferir na S1.
- Na CYCLE83 o simulador conta a primeira picada do topo da peça; no G83 conta do plano R. O fundo é o mesmo, a divisão das picadas muda.
- Nada testado em máquina.

## Achados fora desta ficha
- O CAM em Siemens escreve `D` igual ao número da ferramenta (T4 sai com D4) em `CamPost.cs`. Se a ferramenta só tiver a aresta D1, o corretor fica errado ou o comando dá alarme. Pede ficha própria.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
