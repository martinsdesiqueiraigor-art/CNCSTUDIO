## CODE-TORNO-02: relatório
**Feito:** pedido do Igor em 14/12 (teste do Code web no celular, 3D do torno), sem ficha prévia.
- Ponta da pastilha na altura do centro: o inserto era desenhado com o meio da espessura no centro da peça (a ponta ficava 2 a 4 mm fora da linha de centro). Agora a aresta de corte (contorno do inserto no alto da face de corte) fica na altura do centro, com o corpo e o cabo por baixo. Vale para todas as ferramentas de torno (pastilha, barra interna, rosca, bedames).
- Calço menor que a pastilha: a chapa escura sob o inserto era 16% maior que ele (12% na barra interna). Agora é 90% do inserto, por dentro de todas as arestas (novo `LatheToolShape.Shim`).
- Bedame: o zero (frente do inserto, REF FRENTE) fica na face de corte, na altura do centro; antes o bedame de 8 mm ficava com 4 mm de cada lado da linha de centro. Em X e Z o zero já estava na aresta da frente (lado da face, +Z), igual ao CAM.
**Arquivos:** `src/CncStudio.Core/Scene/SceneMeshes.cs`, `src/CncStudio.Core/Scene/LatheToolShape.cs`, `tests/CncStudio.Core.Tests/CodeTorno02Tests.cs` (novo), este relatório.
**Testes:**
- Aprovados: suíte do Core inteira, 2688 (2 pulados de sempre); novos `CodeTorno02Tests` (27: aresta no centro, cabo abaixo, calço por dentro, para 9 ferramentas).
- Reprovados: nenhum.
- Não executados: `Step.Tests` (não mexi no STEP).
- Teste mestre (8 G-codes): verde (dentro da suíte).
- Testes alterados: nenhum.
**Limitações e pendências:**
- Só o desenho 3D mudou; o corte (simulação XZ), os avisos e o G-code não mudam.
- O desktop usa as mesmas malhas: a ferramenta do torno no 3D do .exe também desce. Conferir no .exe quando o Igor voltar ao PC.
- Fotos antes/depois feitas com three.js headless a partir das malhas do Core (não pelo app inteiro): arquivos do projeto `code-torno-02/antes.png` e `depois.png`.
**Como validar:** na Prévia do PR, Code web → Exemplos → Peças de teste → T1 → Simular → 3D.
1. Vista de frente (eixo da peça): a face de cima da pastilha T1 encosta na linha de centro, corpo para um lado só.
2. Ir até o T3 (bedame): a frente do bedame na linha de centro, não mais centrada nela.
3. Girar a vista até ver por baixo da pastilha: o calço escuro não aparece por fora das arestas.
