## MACRO-SIEMENS-01: relatório

**Feito:**
- S1: os 9 geradores escrevem "Programa pronto" em Siemens. O que muda entre os controles (cabeçalho, número, comentário, ciclo, rodapé) ficou em `ProgramWriter.cs`.
- S2: 8 geradores escrevem "Com parâmetros R": dados em R1, R2… no começo, conferência e cálculo no comando, num arquivo só. Os modelos estão em `samples/macros/geradores/siemens/`. O texto continua só em programa pronto.
- S3: escolha do controle na web e no desktop, arquivo `.mpf` e ajuda dos campos com CYCLE81/CYCLE83 e aresta D1. A web lembra o último controle.

**Corrigido junto:** na web, os botões da Saída ficavam estreitos e colados; agora ocupam a largura toda, como na imagem aprovada.

**Testes:**
- Suíte completa do Core: 3.220 aprovados, 2 ignorados, com o teste mestre (8 G-codes intactos). Depois dela mudou só o comentário da broca em dois geradores; os 302 testes dos geradores foram rodados de novo.
- Fanuc: 68 programas comparados com os de antes da mudança, idênticos.
- Siemens: mesmos movimentos do Fanuc no simulador; na furação, mesmos furos, ordem e fundo. Parâmetro inválido não gera movimento.
- Fora da suíte: 2.169 combinações sorteadas, com "Com parâmetros R" igual ao "Programa pronto" em todas.
- Compilam: App e Web. A tela da web foi conferida no navegador com o Core de verdade, sem o Code em volta; a do desktop, no App sem tela.
- Novos: `SiemensGeneratorTests`. Alterados: nenhum.

**Limitações e pendências:**
- A sintaxe de `CYCLE81`, `CYCLE83` e `MSG` não foi conferida no manual (não consegui abrir o trecho dos ciclos). Falta também o modelo do comando do Igor.
- Nada rodado em máquina. Não testado no .exe do Windows nem na web publicada.
- Na furação em Siemens a ferramenta recua ao topo + folga entre os furos. No programa pronto do Fanuc ela volta a Z50.
- No CYCLE83 o simulador conta a primeira picada do topo da peça; no G83, do plano R. O fundo é o mesmo.
- O desktop não lembra o último controle: abre em Fanuc, como já fazia com a Saída.
- F1 não se aplica: esta ficha não mexe no CAM.
- O achado do D igual ao T no CAM em Siemens já foi corrigido no `dev` (CAM-SIEMENS-D1).

**Como validar:**
1. No Macro, escolher Siemens e "Programa pronto", gerar e simular.
2. Trocar para "Com parâmetros R", abrir no editor, mudar `R4=6` para `R4=8` na furação em círculo: aparecem 8 furos.
3. Pôr `R3=0`: a simulação não move.
4. Voltar para Fanuc: o programa sai como antes.
