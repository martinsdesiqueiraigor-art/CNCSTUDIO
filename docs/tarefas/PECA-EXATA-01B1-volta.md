## PECA-EXATA-01B1: relatório
**Base:** `dev` em af304ed (PR 407 dentro). Ficha e imagens aprovadas pelo Igor em 29/12/2026. É o primeiro dos dois PRs: muda o que entra no plano; os nomes e o porquê nas telas vêm no segundo.

**Feito:**
1. **Fatia 1, modelo da peça.** Cada região (degrau, bolsão, rebaixo, janela, furo) tem um nome que não muda ao virar a peça, e os lados por onde abre. Quando a borda lida não cobre a peça toda (peça deitada), o contorno sai do plano, com o motivo.
2. **Fatia 2, furos por uma regra só.** CAM e Assist leem igual. O rebaixo com furo no meio é da fresa, com fundo plano, e a broca começa dali. Acima de 0,5° o furo é inclinado, com Ø e ângulo no aviso. Furo de lado diz o lado.
3. **Fatia 3, bolsões, degraus e janelas.** Entram no plano o bolsão aberto de um lado, o degrau que não dá a volta e a janela passante. Na janela de canto vivo, o cartão diz o raio que sobra. Face com a peça por cima fica fora, com aviso.
4. **Peça F3.** Só STEP, feita para esta etapa, com R5 nos cantos internos em pé. Os testes novos com peça usam ela.
5. **Documentos.** Plano mestre, arquitetura, página do Assist e lista de defeitos (C7 e N16 a N19 corrigidos, C8 em parte, N15 sem "em rascunho").

**Achado no caminho:** com a F3 deitada, a parede de um bolsão tapado pela peça aparecia como fundo a usinar, barrada só pela falta de fresa comprida. Corrigido nesta fatia, com teste que falha sem a correção.

**Corrigido depois do teste no `.exe` (29/12):** clicar na parede do rebaixo Ø16 e escolher "Furação" criava a operação; a recusa só aparecia na lista dos furos. Agora o menu, a criação e o "Trocar seleção" recusam com o mesmo motivo. O teste usa a face do raio do clique.

**Aviso grave falso (N20), autorizado pelo Igor no cartão de 29/12:** o Gerar da F3 travava no "Furo Ø24: interpolar". O programa estava certo; a leitura do conferidor (`PathProgram.cs`) pulava um rápido válido depois da troca de ferramenta. São 5 linhas, sem mexer em percurso. O teste da F3 agora passa pelo mesmo conferidor da tela: 16 operações conferidas, nada grave, sem corte na peça.

**Arquivos:** `src/CncStudio.Core/Cam3D/` (`PartRegions.cs` novo, `HoleRecognizer.cs`, `MeshFeatures.cs`, `FaceMenu.cs`), `src/CncStudio.Core/Cam/` (`JobFromGeometry.cs`, `JobPart.cs`, `ModelReview.cs`), `src/CncStudio.Core/Assist/` (`StepPlanSource.cs`, `Planner.cs`, `PlanDone.cs`, `PlanPocket.cs`, `PlanStamp.cs`), `AssistView.Plan.cs`, `JobView.Part3D.cs`, testes, `tests/pecas-teste/F3/` e documentos.

**Testes:**
- Aprovados: suíte do Core, 3.968 aprovados e 2 ignorados (já eram), com o teste mestre e as peças F1 e T1.
- F3 em STEP (à mão, no Linux): `CncStudio.Step.Tests`, 26 aprovados e 6 ignorados (os da ponte). **Não rodam no GitHub**, porque o Core não lê STEP. Conferem nome, medida e lado de cada região contra o desenho, os nomes nas 6 posições, o plano gerado e simulado sem rápido no material, e que nenhuma das 6 posições corta a peça, mesmo com fresa comprida.
- F3 na tela do Assist, sem o Windows: de pé, 10 partes no plano; deitada, o contorno fica fora com o motivo.
- Reprovados: nenhum.
- No `.exe` (29/12, PC do Igor): passos 1, 2, 3 e 6 passaram; o 5 falhou e foi corrigido, falta repetir; o 4 travou no aviso falso N20, corrigido, falta repetir.
- Não executados: máquina.
- Teste mestre (8 G-codes): verde. Nenhum G-code de referência mudou.
- Testes alterados, autorizados na ficha (Igor, 29/12):
  - `AssistStepF1Tests.Bolsao_aberto_fica_fora_com_aviso`, agora `Bolsao_aberto_de_um_lado_entra_com_a_borda_mista`.
  - `AssistStepF1Tests.Plano_da_F1_usa_as_ferramentas_do_armario_na_ordem_certa` e `Aplicado_no_CAM_gera_sem_erro_e_deixa_o_bolsao_no_fundo_do_modelo`: ganham a operação do bolsão aberto.
  - `HoleRecognizerTests.Furo_com_degrau_fica_de_fora_com_a_razao`, agora `Furo_com_rebaixo_fura_a_partir_do_fundo_do_rebaixo`.
- Teste alterado fora da ficha, autorizado pelo Igor no cartão de 29/12: em `AssistRepete01Tests`, a peça montada no teste perdeu a janela de 20 × 20, que o plano agora vê. Nenhum valor esperado mudou.

**Limitações e pendências:**
- Girar a peça não refaz a altura do bruto: na F3 deitada fica 30, e a peça tem 140. Já é assim no `dev`. Ao girar, digite a altura.
- Os nomes fixos ainda não aparecem nas telas. O Assist numera os cartões de bolsão pelo tamanho, na posição atual; de pé, na F3, já bate com o nome fixo. Deitada, pode não bater até o segundo PR.
- Na F3 deitada o Assist sugere "Bolsão 1, 8 × 10, 25 mm de fundo, aberto": é o fundo reto entre os dois raios R5. Não corta a peça, mas os raios continuam pedindo a posição de pé.
- Janela com parede inclinada ou raio na borda fica fora, com aviso.
- A recusa da Ø10 em canto R5 (N4) continua aberta.

**Como validar no `.exe`:** só com a F3, em `tests/pecas-teste/F3/`. Copiar `F3.step` e `F3.casillas-ferramentas` para uma pasta.
1. CAM → Ferramentas → Importar banco → `F3.casillas-ferramentas`. O Assist procura em todos os bancos da fresa, então as ferramentas sugeridas podem vir de outro banco. Trabalho fresa novo → abrir `F3.step`. Bruto: 144 × 94 × 30, com 2 mm de sobra em volta.
2. Assist → fonte "Peça STEP do Trabalho", Alumínio 6061, Sugerir plano. Esperado: Degrau 1, Degrau 2, 2 furos Ø8, Rebaixo Ø16, Janela, Bolsão 1 (aberto), Bolsão 2, Bolsão 3, Furo Ø24, furo Ø8 no bolsão e o contorno da peça.
3. Nas observações: 2 furos inclinados fora (Ø8 a 5° e a 15°) e 1 furo de lado fora (Ø6 em X−).
4. Revisar, aplicar no Trabalho, Gerar e simular no Code. Esperado: nenhum rápido no material, fundo plano no rebaixo Ø16 e a janela aberta de um lado ao outro.
5. No CAM, clicar na parede do rebaixo Ø16 do topo e pedir furação. Esperado: recusa, dizendo que o rebaixo é da fresa.
6. Trabalho novo com a F3, girar com "Y −90°" antes de criar operação, e sugerir. Esperado: nenhum contorno no plano, e "Contorno da peça: nesta posição a borda que o Assist consegue ler não cobre a peça toda".
