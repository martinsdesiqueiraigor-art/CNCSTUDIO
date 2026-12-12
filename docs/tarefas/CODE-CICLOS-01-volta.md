## CODE-CICLOS-01: relatório
**Feito:**
- **S1 (Core):** `LatheCycleTemplates`, com os 10 ciclos do torno Fanuc (formato de 2 blocos 0i/21i) que o simulador executa: G71, G72, G73, G70, G90, G94, G76, G92, G75, G74. `Build` monta o bloco inteiro: T (comentário), G50 só com G96, G96/G97 S M3/M4 M8, G00 de aproximação, o ciclo, o perfil e o recuo G00 + M9. Nada é suposto: campo vazio fica fora do bloco e obrigatório vazio vira problema. Campos em µm só aceitam inteiro. Rosca com G96 é problema. O G83 ficou fora porque o torno ignora G80–G89.
- **S2 (web):** botão **Ciclo** no grupo AJUDA da barra do Editar.
  - Abre a folha de baixo com a lista só de texto e os filtros Todos/Desbaste/Rosca/Canal-Furo.
  - Ao escolher um ciclo, abre o assistente em 3 passos (Cabeçalho, Aproximação, Ciclo). Os campos em µm mostram o valor em mm embaixo.
  - A prévia fica fixa embaixo, com o aviso em âmbar ou verde.
  - "Inserir no programa" põe o bloco depois da linha do cursor, numa só ação (um Desfazer tira tudo).
  - Avisa quando o comando não é Fanuc ou o programa parece de fresa.
- **S3 (web):** desenho de cada ciclo em `CycleDrawing`, com a cota do campo tocado acesa em laranja. Os rótulos foram reposicionados para não se sobreporem.
- **S4:**
  - `LatheCycleReader.Read` lê o ciclo da linha do cursor. Aceita o cursor em qualquer um dos 2 blocos. Lê a aproximação G00 (aceita M8 nela), o cabeçalho T/G50/G96-G97/M3-M4, o recuo G00 + M9, os passes extras do G90/G92/G94 e o perfil.
  - Na lista aparece "Ler do programa: Gxx da linha N", e o botão vira "Atualizar no programa", que troca as linhas lidas numa só ação.
  - Tabela de pontos do perfil para G71/G72/G73 ("+ ponto" e ✕). `NextFreeN` sugere o próximo N livre, que aparece no campo. No G70, os N vêm do último G71/G72/G73 antes do cursor.
  - O último uso de cada ciclo fica guardado em `cc.cycle.<G>`, num texto simples, sem JSON, porque o WASM não tem JSON por reflexão.
  - Corrigida a margem da rolagem da folha: a coluna da direita saía da tela no celular.

**Arquivos:**
- src/CncStudio.Core/Editing/LatheCycleTemplates.cs e LatheCycleReader.cs (novos)
- src/CncStudio.Web/CyclePanel.cs, CycleDrawing.cs e MainView.Cycles.cs (novos)
- MainView.axaml e MainView.EditorBar.cs
- tests/CncStudio.Core.Tests/CodeCiclos01Tests.cs (novo)
- docs/tarefas/CODE-CICLOS-01.md

**Testes:**
- Aprovados:
  - CncStudio.Core.Tests completo: 2.637 aprovados, 2 pulados (os mesmos de antes no dev).
  - Filtro CodeCiclos01Tests: 16 aprovados. Cada bloco gerado roda no `ProgramAnalyzer` do torno sem erro. Montar, ler e montar de novo dá as mesmas linhas para todos os ciclos.
- Reprovados: nenhum.
- Teste mestre (8 G-codes): verde, dentro da suíte.
- Testes alterados: nenhum.

**Conferido na nuvem:** web publicada e aberta no Chromium, em 412×860 com toque e em 1280×720, usando "Usar sem conta" e o exemplo REBAIXO_CANAL.
- Lista com os filtros.
- G76 com o campo aceso no desenho.
- "Ler do programa" no G71 (cabeçalho completo; o perfil tem G03 e F, então fica como está) e "Atualizar no programa" (linhas 5–10 trocadas e selecionadas).
- G75 lido com o recuo e atualizado.
- G75 novo já vem com o último uso.
- G71 novo com P30/Q40 sugeridos e a tabela de pontos gerando "N30 G00 X24.".

Fotos em /mnt/project-files/code-ciclos-01/fotos/, fora do repositório.

**Limitações e pendências:**
- Ao atualizar, o assistente reescreve no seu formato:
  - O M8 que estava na aproximação passa para a linha da rotação.
  - "M03" vira "M3".
  - "G00 X.. Z.. M09" no recuo não é lido; essa linha fica como está.
- O perfil com arco, F, U/W incremental ou outros comandos não vai para a tabela: ao atualizar, ele fica como está e só as linhas do ciclo mudam. O mesmo vale para um perfil em outro lugar do programa.
- A tabela é só de retas (tipo I). Arco no perfil fica para depois, se o Igor quiser.
- MCS (ISO e nativo) é a CODE-CICLOS-02, como na ficha.
- `GCodeHelp.cs` ainda diz que o G73 é "não suportado", mas o simulador já faz o G73. Está fora do escopo, fica anotado.
- Não testado: o celular real com o teclado aberto (a prévia encolhe abaixo de 560 px de altura) e o .exe (a ficha é só da web).

**Como validar:** Prévia do PR, no celular e no PC.
1. Abrir o exemplo REBAIXO_CANAL, ir em Editar e tocar em **Ciclo** (no fim da barra, em AJUDA).
2. Escolher G76, preencher e conferir a prévia e o aviso. Tocar num campo acende a cota no desenho. Inserir e depois Desfazer.
3. Pôr o cursor na linha do G75 (ou do G71) e abrir Ciclo. Tocar em "Ler do programa", mudar um valor e tocar em "Atualizar no programa".
4. Abrir G71 novo: P e Q vêm com o próximo N livre. Preencher 2 ou mais pontos na tabela e inserir.
5. Abrir de novo o mesmo ciclo: os valores do último uso aparecem.
