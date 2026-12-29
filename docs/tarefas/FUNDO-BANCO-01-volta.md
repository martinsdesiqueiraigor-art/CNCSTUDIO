## FUNDO-BANCO-01: relatório
**Base:** `dev` em e3aac4f (PR 409 dentro). Pedido do Igor no cartão de 29/12/2026: "Mesclar e corrigir os dois pontos". Os dois vieram do teste do PR 409 no `.exe`, com a F3.

**Feito:**
1. **Fundo fechado (N21).** Na simulação vista por baixo, a janela e os furos passantes agora aparecem abertos. O fundo do bruto era desenhado sempre inteiro, mesmo onde a ferramenta atravessou. Era só o desenho: o cálculo do material não mudou. O bruto redondo e o tubo também deixam de ter um fundo quadrado.
2. **Banco trocado (N22).** Com duas janelas do programa abertas, a última a gravar devolvia a configuração inteira ao que ela tinha lido ao abrir. No teste havia dois processos do `.exe`: o segundo foi aberto antes da escolha do banco e, ao fechar, gravou o banco antigo por cima. O mesmo podia acontecer com zeros (G54 a G59), setups e máquinas. Agora cada janela grava só o que ela mudou, e duas gravações ao mesmo tempo esperam uma pela outra.
3. **Documentos:** PLANO-MESTRE, lista de defeitos e ficha PECA-EXATA-01B sem "em rascunho" sobre o PR 409.

**Arquivos:** `src/CncStudio.Core/Scene/HeightMapContour.cs`, `src/CncStudio.Core/Files/SharedSettings.cs` (novo), `src/CncStudio.App/Settings/AppSettings.cs`, testes e documentos. O formato do `config.json` não mudou. Aparece ao lado dele um arquivo vazio, `config.json.trava`.

**Testes:**
- Suíte do Core: 3.996 aprovados e 2 ignorados (já eram), com o teste mestre (8 G-codes). Nenhum teste existente nem G-code de referência mudou.
- Os testes novos do fundo foram rodados também sem a correção: 4 dos 5 reprovam. O que passa confere o caso sem furo passante, que não muda.
- Banco, com a janela do programa no Linux: uma janela só guarda a escolha; duas janelas perdiam a escolha antes da correção e guardam depois.
- `LoteA01ViewTests` (config.json estragado) continua verde. Os testes de tela passam a rodar uma classe de cada vez, porque a pasta da configuração é uma só no processo.
- F3 gerada pelo plano do Assist e simulada até o fim no Code, no Linux: janela, furo Ø24 e furos Ø8 abertos por baixo.
- Velocidade ao refazer todos os blocos, numa peça com 4 passantes e grade fina: 95 ms, contra 96 ms antes, com 7% menos triângulos.
- Não executados: `.exe` no Windows, o play em tempo real na placa de vídeo, o resto dos testes de tela, máquina.

**Limitações:**
- A escolha feita numa janela não aparece na outra que já está aberta; vale na próxima abertura.
- Se as duas mudarem o mesmo campo, vale a última a gravar. Zeros, setups e máquinas são juntados item a item.
- O banco continua fora do trabalho, como decidido antes: abrir um trabalho não troca o banco ativo.
- A proteção só vale entre janelas desta versão. Uma versão antiga aberta junto ainda grava tudo por cima.

**Como validar no `.exe`** (com a F3 de `tests/pecas-teste/F3/`):
1. Abrir o programa da F3 no Code, ir ao fim da simulação e olhar por baixo no 3D. Esperado: a janela, o furo Ø24 e os furos Ø8 abertos de um lado ao outro.
2. Dar play em 50× com o 3D aberto. Esperado: tão fluido quanto antes.
3. Abrir o Casillas duas vezes. Na segunda janela, escolher o banco F3 na faixa do CAM. Fechar a segunda e depois a primeira. Abrir de novo. Esperado: banco F3 ativo e o trabalho da F3 sem faltas.
