## CAM-SUPERF-01: relatório
**Feito:**
- Fatia 1: o Desbaste 3D pode fazer uma passada que segue a superfície depois dos níveis, só onde ficou material entre eles, com as mesmas sobras e o mesmo limite.
- Fatia 2: caixa "Acompanhar a superfície depois dos níveis" (nasce desmarcada) e campo "Passo lateral" (nasce vazio), gravados no trabalho só com a caixa marcada.
- Fatia 3: conferência e este relatório.

**Arquivos:**
- Core: `SurfaceFollowPass.cs` (novo), `SurfaceRoughing.cs`, `Surface3D.cs`, `CamJobJson.cs`, `CamJobInfo.cs`.
- App: `JobView.Props.cs`.
- Testes: `CamSuperf01Tests.cs` (novo).

**Testes:**
- Aprovados: suíte inteira do Core, 3455 (uma vez, no fim); 2 pulados, o mesmo número do relatório anterior
- Reprovados: nenhum
- Não executados: `CncStudio.Step.Tests` (o STEP não foi mexido) e o .exe do Windows
- Teste mestre (8 G-codes): verde, sem programa de referência alterado
- Testes existentes alterados: nenhum

**Medido na calota (simulação, sobra depois do desbaste / tempo de corte do desbaste):**

| Trabalho | Sem a passada | Com a passada de 1,5 mm |
| --- | --- | --- |
| F2, op. 2 | 4882 mm³ / 76 s | 2787 mm³ / 151 s |
| F1, op. 7 trocada para Topo Ø6 com limite Ø40 | 4882 mm³ / 76 s | 2787 mm³ / 151 s |
| F1, op. 7 como está (Topo Ø16, peça inteira) | 8370 mm³ | 8326 mm³, com o corte total do programa indo de 10,3 para 18 min |

- Corte além da peça: 0 em todos. A sobra do fim do programa não muda (296 mm³ na calota da F2).
- A ficha dizia 2764 mm³. A diferença é de propósito: o percurso ficou 0,02 mm acima da sobra pedida, para a reta entre dois pontos nunca entrar nela.

**Conferido na tela (Linux, 1280×720, F2 com o armário da F1, mouse e teclado de verdade):**
- Marcar a caixa sem o passo e dar OK: operação Incompleta, com "falta Passo lateral da superfície".
- Passo 1,5 e Enter: gera, e "Ver sobra" mostra a calota quase toda só com o sobremetal.
- Validar: nada grave, sem corte além da peça nem rápido no material. Entra um item para conferir, o da descida a prumo.
- Desmarcar e dar OK: programa e trabalho idênticos aos de antes.
- Salvar e abrir de novo mantém a caixa e o passo.

**Limitações e pendências:**
- A passada pode descer a prumo no material, cerca de um passe em Z. O aviso aparece em toda operação com a caixa marcada.
- Sem limite, ela percorre a peça inteira. Na F1 como está, não compensa.
- Com o Z topo acima do bruto, um trecho corta no ar.
- Nas faces da calota viradas para Y ficam degraus entre as linhas; passo menor deixa menos.
- Desmarcar a caixa e salvar apaga o passo do arquivo.
- Falta conferir no .exe do Windows.

**Como validar:** abrir `tests/pecas-teste/F2/F2.casillas-job` com o armário da F1.
1. Op. 2, Estratégia: marcar "Acompanhar a superfície depois dos níveis" e OK. A operação fica Incompleta.
2. Digitar 1,5 no Passo lateral e OK. Ligar "Ver sobra": a calota fica quase toda na cor do sobremetal.
3. Validar: nada grave na op. 2, só a descida a prumo para conferir.
4. Salvar, abrir de novo e conferir a caixa e o passo.
5. Desmarcar e OK: o tempo da operação volta para 1 min 22 s.
