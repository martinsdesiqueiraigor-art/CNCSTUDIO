# Ficha CAM-FACE3D-01: acabamento 3D nas faces escolhidas
Tamanho: G · Aprovada pelo Igor em 24/12 ("Aprovar como está")
Base: origin/dev em 859b3d7 · Ramo: ajuste-CAM-FACE3D-01
Objetivo: clicar na calota, escolher "Acabamento 3D", e a esférica corta só naquela face, sem desenhar nem escolher um limite.
Pode mexer: `SurfaceFinish`, `DropCutter`, `Surface3D`, `JobFromGeometry`, `JobGeometry`, `FaceMenu`, `CamLeftover`, `CamJobInfo` e `CamJobJson` no Core; `JobView.PartTree`, `Part3D`, `LimitPick`, `Geometry` e `Props` no App.
Não pode mexer: desbaste 3D, bolsões, torno, Assist, Code.
Testes autorizados a mudar: nenhum. Se algum precisar: parar e perguntar.
Programas de referência: nenhum previsto para mudar (F1 e F2 continuam com o limite Círculo Ø40).

## O que muda
- **Escolher:** superfície curva ou chanfro, na peça ou na árvore, oferece "Acabamento 3D". Ctrl soma faces, todas numa operação só. O menu da calota deixa de dizer "Parede inclinada" e de oferecer Chanfro.
- **Operação:** "Limite de área" passa a "Onde cortar" no acabamento: peça inteira, faces escolhidas ou um contorno, um por vez. Trocar seleção, + Adicionar e ✕. Ferramenta, passo e tolerância nascem vazios (ou com os valores iniciais); só esférica. Z do fundo lido das faces.
- **Caminho:** linhas ao longo de X em zigue-zague, só onde a esférica encosta nas faces, até a borda. A altura vem da peça inteira, então as vizinhas não são invadidas.
- **Ponta abaixo da face:** num chanfro quem encosta é o lado; a operação avisa até que Z a ponta vai.
- **Sobra:** cobrada desta operação nas faces escolhidas e no que ela cortar.
- **Peça trocada:** face não achada deixa a operação Incompleta.

Não resolve: canto entre calota e fundo (etapa 8), parede em pé (recusada, com o motivo). Faces longas e finas têm muitas subidas.

## Fatias
1. Cálculo por faces, com testes.
2. Criar pela escolha, com a sobra contada nas faces.
3. "Onde cortar" na operação, salvar e abrir.
4. Conferência com F1 e F2, fotos e relatório.

## Pronto quando (Windows)
- F2: clicar na calota e em "Acabamento 3D" cria a operação com a face escolhida e os campos vazios pendentes.
- Esférica Ø6, passo 0,2 e tolerância 0,002: o percurso cobre só a calota.
- O Validar não acusa corte além da peça nem rápido no material nessa operação.
- Somar outra face e tirar no ✕ volta ao mesmo programa.
- Salvar e abrir de novo mantém as faces.
