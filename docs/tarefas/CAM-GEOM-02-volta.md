## CAM-GEOM-02: relatório
(O ramo e os commits saíram com o nome CAM-GEOM-01, que já era da missão da fresa, PR 372.)
**Feito:** (telas aprovadas pelo Igor em 25/12/2026; um commit por etapa. Este ramo sai do TORNO-STEP-01, PR 382, e leva o commit dele junto)
- **Telas:** Novo, Abrir, Salvar e Abrir peça ficam na linha do topo, nas três abas. O Início começa um trabalho novo e mostra os que estão abertos, com Continuar. O torno segue o padrão da fresa: árvore dividida, avisos em uma linha. "Abrir peça" lê STEP, STL ou DXF.
- **Geometrias do torno:** a parte de cima da árvore lista Faces, Diâmetros externos, Furo do centro e, em violeta, "Não é de torno" (furos fora do centro, que não mudam o perfil). Lista, 3D e Perfil andam juntos; Ctrl soma. O 3D mostra a peça mesmo sem operação. Com uma operação escolhida, o clique preenche os campos dela: face da frente no Faceamento, linhas seguidas no Torneamento, fundo no Canal, diâmetro na Rosca, furo na Furação, face de trás no Sangramento.
- **Inspecionar (torno e fresa):** chave no menu do botão direito parado, junto com Enquadrar a peça e Limpar a escolha; arrastar com o direito continua movendo a vista. Fica ligada enquanto se cria e edita. No 3D, quadro com as medidas; no Perfil, cotas de desenho (comprimento, Ø, R, chanfro, ângulo do cone). **Shift + clique mede a distância** até a geometria de antes, sem mudar a escolha, só quando são paralelas. O primeiro Esc apaga as medidas; o segundo limpa a escolha.
- **Criar pela geometria:** o painel mostra as medidas, onde ela é usada e as operações que ela permite. A operação nasce com o trecho marcado; ferramenta, passo e avanço ficam vazios.

**Arquivos:**
- Core: `LatheGeometryList`, `LatheFromGeometry`, `LatheInspect`, `MeshInspect` (novos); `LatheRevolution` (malha na posição do torno), `MeshFeatures` (triângulo do clique)
- App: `CamShell`, `CamView`, `CamHomeView`, `CamTree`, `CamColors`, `AvisosConsole*`; `LatheJobView*` (novos `.PartGeometry` e `.Inspect`), `LatheProfileView*`, `JobSceneView`; `JobView*` (novo `.Inspect`), `MillJobSceneView`; `GlSceneView`, `InspectOverlay` (novo)
- Testes: `LatheGeometryTests`, `MeshInspectTests`, `CamGeom01Tests` (novos), `RealWindow` (Esc e ponto na tela)

**Testes:**
- Aprovados: suíte completa do Core, 3519 (2 já eram ignorados); `CamGeom01Tests` (4) e `CamTyping02Tests` (3), com janela real do Windows
- Reprovados: nenhum
- Não executados: `CncStudio.Step.Tests` (o projeto STEP não mudou)
- Teste mestre (8 G-codes): verde, sem mudança
- Testes alterados: nenhum. Em `TornoStep01Tests`, a flange de teste passou de `private` para `internal`, para ser usada pelos testes novos

**Limitações e pendências:**
- O `.casillas-job` guarda o perfil, não a peça 3D. Trabalho reaberto mostra no 3D o perfil girado, sem os furos fora do centro, até abrir a peça de novo.
- Rosca interna: o clique preenche só o Z, porque o furo desenhado não é o Ø nominal.
- Canal de face: as medidas continuam digitadas.
- "Em corte" e "Pintar" valem para a simulação; na peça sem operação escolhida, só "Transparente" muda a vista.
- Na fresa, com o Inspecionar ligado, o menu de operações não abre no clique da face, para não cobrir a medida; elas continuam no painel.
- Usado à mão no `.exe`, num trabalho com a flange e 4 operações: menu do botão direito, medidas no 3D e no Perfil, Shift + clique (16 mm entre a face da frente e o ressalto), linhas não paralelas e os dois Esc. Daí saiu um ajuste: com cota na tela, a trajetória do Perfil fica apagada, porque a medida se perdia no meio dos passes (conferido por foto com o T1, não no `.exe`). Na fresa, conferido só na janela de teste.

**Correções de 25/12 (depois do teste do Assist do torno):**
- Furo passante: o clique no furo soma a ponta da broca no Z do fundo, também quando a broca é escolhida ou trocada depois. Sem Ø ou ângulo da ponta no banco, nada é somado. Z digitado fica como está.
- Nome: a peça só dá nome ao trabalho que ainda se chama TORNO ou que recebeu o nome da peça anterior.
- Testes: Core completo, 3521 aprovados, 0 falhas, 2 já ignorados; novos `LatheDrillTipTests` (2) e um em `CamGeom01Tests`. `CamGeom01Tests.Operacao_nasce_da_geometria_escolhida` é instável neste PC: falhou por tempo esgotado no clique também sem estas correções (2 de 3 vezes no commit anterior; 5 de 5 com elas). O teste não foi alterado. Não testado no `.exe`.

**Como validar:** `Bolted Flange.step`
1. Início, Trabalho de torno, Abrir peça: a árvore mostra 3 faces, Ø44, Ø100, furo Ø24 e "6 × Furo Ø9 em Ø70" em violeta.
2. Clicar no Ø44 no Perfil, no 3D ou na lista: acende nos três e o painel oferece Torneamento externo, Canal radial e Rosca externa.
3. Botão direito parado, Inspecionar: clicar nos trechos mostra as cotas. Na face da frente e depois Shift + clique no ressalto: 16.
4. Criar um Faceamento e clicar na face da frente: "Z da face pronta" recebe 0.
5. Na fresa, com a mesma peça no 3D, repetir o passo 3.
