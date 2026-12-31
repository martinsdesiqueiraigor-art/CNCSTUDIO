<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoPcGfywrETowrw1bJFpygRq)_

## CAM-LOTE-A: relatório
Quatro correções do passo 1 do [plano mestre](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/blob/dev/docs/PLANO-MESTRE.md), um commit cada. Sem ficha: a ordem do Igor foi dada na conversa do projeto, em 29/12/2026. Base: `dev` em add393e.

**Feito:**
1. **N1, material no Assist.** Causa: ao abrir o Assist, a biblioteca do usuário era lida, mas a lista de materiais da fresa continuava com os itens de fábrica, e o cálculo usa a posição na lista. Agora as três listas (fresa, torno e teste rápido) mudam junto com a biblioteca. O material escolhido continua pelo nome. Se ele saiu da biblioteca ou mudou de nome, fica sem escolha, nunca com o vizinho.
2. **N2, colisão ao abrir pelo arquivo.** Causa: o programa era lido antes de a licença ser confirmada, a conferência não rodava e ninguém a chamava de novo. Agora ela roda quando a licença chega. Enquanto não chega, a linha PERCURSO diz "não conferido: falta confirmar a licença".
3. **A8, DXF espelhado.** Círculo, arco e polilinha com a normal para baixo (−Z) entram no lugar certo.
4. **D2, `config.json`.** A gravação usa arquivo temporário e troca. A cada abertura boa fica uma cópia (`config.json.anterior`). Arquivo ilegível é guardado como `config-ilegivel-DATA.json`, vale a cópia boa e aparece um aviso ao abrir. Sem cópia boa, o aviso diz que abriu com a configuração de fábrica. Se nem der para guardar o arquivo ruim, nada é gravado por cima dele.

**Mudança para saber:** no DXF, círculo, arco ou polilinha em plano inclinado ou de pé (por exemplo, desenhado na vista de frente) agora fica de fora, com aviso. Antes entrava como se estivesse na vista de cima.

**Aviso novo na tela (D2):**

![Aviso ao abrir com a configuração estragada](imagens/CAM-LOTE-A-aviso-config.png)

**Arquivos:** `DxfImporter.cs` e `Files/GuardedTextFile.cs` (novo) no Core; `AssistView*.cs`, `MainWindow.PathCheck.cs`, `MainWindow.Account.cs`, `MainWindow.axaml.cs` e `AppSettings.cs` no App.

**Testes:**
- Suíte do Core inteira, uma vez, em 6 partes ao mesmo tempo: 3.807 aprovados, nenhum reprovado, 2 ignorados (já eram). Inclui o teste mestre (8 G-codes).
- Testes de tela do Windows (`CncStudio.App.Tests`): os 3 novos passam. 3 antigos falham, e falham igual no `dev` sem este PR: `AssistEstrategia01ViewTests` (2 casos) e `CamTyping02Tests.Torno_clique_num_campo...`. Não mexi neles. `CamGeom01Tests` falhou com o PC ocupado pela suíte e passou sozinho (5 de 5).
- Novos: `LoteA01DxfTests`, `LoteA01GuardedFileTests` (Core) e `LoteA01ViewTests` (tela). Os de N1 e N2 foram rodados antes da correção e falharam como nos defeitos vistos na tela.
- Testes antigos alterados: nenhum. Só o apoio `RealWindow.cs` ganhou um jeito de abrir a janela principal, e o projeto de teste passou a copiar a `F1-unico.nc`.
- Programas de referência trocados: nenhum.
- Os testes usam pastas temporárias. O `config.json` do Igor não foi lido nem gravado.

**Limitações e pendências:**
- Não conferido na tela por uma pessoa: fica para o teste final, abaixo.
- DXF real espelhado, saído de um CAD: não testado, os arquivos de teste foram feitos à mão.
- A cópia boa é da última abertura. O que mudou durante o uso, depois dela, não está nela.
- Voltar para uma versão antiga do Casillas continua com o defeito D2 naquela versão.

**Como validar no `.exe`** (no PC, `C:\Projetos\_teste-lote-a`; roteiro completo no `ROTEIRO.md` de lá):
1. **N1:** com um material duplicado na biblioteca, abrir o Assist direto, sem passar por Bibliotecas. A lista mostra o duplicado. Alumínio 6061 calcula com os dados do Alumínio 6061.
2. **N2:** abrir `F1-T7-Z20.nc` pelo arquivo, sem mexer no texto: Erros (1), linha 9081, `G0 B-90.`. A `F1-unico.nc` dá Erros (0).
3. **A8:** no CAM, abrir `espelhado.dxf`: placa de 100 × 60, furo Ø10 em X30 Y20 e furo Ø16 em X70 Y40, os dois dentro da placa. O `espelhado-e-inclinado.dxf` mostra o aviso de 1 CIRCLE fora do plano.
4. **D2:** com o `config.json` de teste cortado no meio, abrir: aparece o aviso. Fechar e abrir de novo: sem aviso, e a biblioteca continua lá.
5. **F1:** abrir `F1.casillas-job` no CAM, gerar e simular como antes.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
