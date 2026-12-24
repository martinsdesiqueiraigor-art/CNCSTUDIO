# Ficha CAM-GEOM-01: escolher geometria pela árvore e pela peça
Tamanho: G · Aprovada pelo Igor em 24/12 ("Aprovar como está")
Base: origin/dev em ea842fa · Ramo: ajuste-CAM-GEOM-01
Objetivo: no CAM da fresa, escolher faces e arestas pela árvore ou clicando na peça, ver qual é ao passar o mouse, com o Z de cada uma, e definir o limite do desbaste 3D clicando na aresta.
Pode mexer: `MeshFeatures`, `JobGeometry`, `JobFromGeometry`, `Surface3D`, `CamJobJson`, `CamJobInfo` e a classe nova da lista no Core; `JobView`, `CamTree`, `MillJobSceneView` e `GlSceneView` no App.
Não pode mexer: torno, cálculo de trajetória, tela do Assist, tela do Code. O Assist e a aba Modelo 3D usam o mesmo reconhecimento de faces e recebem a correção do STEP.
Testes autorizados a mudar: nenhum. Se algum precisar: parar e perguntar.
Programas de referência: nenhum previsto para mudar.

## O que muda
- **Árvore, dentro de Peça:** Faces (Fundos e topos, Furos e pinos, Superfícies curvas e chanfros, Paredes e face de baixo) e Arestas (Fechadas, Abertas). Cada linha com nome e Z. Iguais ficam numa linha só ("4 × Furo Ø9"), que abre. Os contornos do trabalho ficam num grupo próprio, com o número das operações que usam cada um.
- **Mouse:** passar na linha acende a geometria na peça em branco; passar na peça acende a linha. Clique escolhe (laranja), Ctrl + clique soma ou tira, Esc limpa. Vale igual na árvore e na peça. O menu da face continua.
- **Propriedades:** Z de cima, Z de baixo, diâmetro e os botões para criar operação com a escolha. O que não serve fica apagado, com o motivo.
- **Limite do desbaste e do acabamento 3D:** botão "Escolher na peça" e clique numa aresta fechada. Fica guardado no trabalho como geometria da peça; se a aresta sumir, a operação fica Incompleta. O Z só identifica a aresta: o limite vale em X e Y.
- **Correção no STEP:** as 4 paredes e os 4 raios do bolsão da F1 saíam como uma face só. As faces do STEP também são lidas da malha, como no STL: não são exatas.

Fora desta ficha: criar operação 3D a partir de face curva (etapa 7) e escolha de várias faces para bolsão aberto (etapa 8).

Durante o código entrou também uma linha em `WallSection` (a leitura da parede clicada): na F1, "Contorno por dentro" recusava os furos Ø9 como contrassaída por causa de triângulos tortos da malha, e a imagem aprovada mostra a operação disponível.

## Fatias
1. Reconhecer e dar nome: correção do STEP, grupos, nomes e Z.
2. Árvore e peça ligadas.
3. Limite pela aresta.
4. Conferência: fotos com a F1, teste com a F2 e relatório.

## Pronto quando (Windows)
- F1 em STL e em STEP: 59 faces e 39 arestas.
- Mouse em "Superfície curva" acende a calota; clicar num furo na peça marca a linha dele.
- F1, op. 7: clicar na aresta Ø40 cria o limite, e ele continua depois de salvar e abrir.
- O limite pela aresta dá o mesmo programa que o "Círculo Ø40" da lista.
- Trabalho só com DXF, 2D e torno: como antes.

## Como trabalhar
- Durante a fatia: só o projeto mexido e a classe de teste da área. Suíte inteira do Core uma vez, antes do PR.
- Um commit por fatia. PR em rascunho para o `dev`, sem merge.
- Volta em `docs/tarefas/CAM-GEOM-01-volta.md`.
