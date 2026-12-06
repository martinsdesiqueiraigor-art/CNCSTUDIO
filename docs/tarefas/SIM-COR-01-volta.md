## SIM-COR-01: relatório
**Feito:**
- Fatia 1 (torno): `TurningStock` guarda, por fatia, o T que cortou o externo e o T que cortou o furo (entram no Snapshot e voltam junto com o perfil). `LatheSolidRenderer.EmitQuads` ganhou uma versão que passa o T de cada superfície (anéis: a fatia mais rebaixada; fatia vazia: quem a esvaziou). `SceneMeshes.Turning` usa `palette.Machined(0.35, T)`. Web: botão da paleta e legenda também no torno.
- Fatia 2 (4º eixo e 3+2): `VoxelStock` guarda 1 byte por voxel com o T de quem o tirou (criado só no primeiro corte com número T; até ~12 MB nas peças maiores). Não entra no Snapshot: um voxel só sai uma vez, e o que volta a ser material não tem a cor lida. `VoxelMesh` pinta a face cortada com a cor do T do voxel vizinho vazio.
- Fora do modo técnico nada muda (a paleta realista ignora o T).

**Arquivos:** src/CncStudio.Core/Simulation/TurningStock.cs, TurningSimulator.cs, VoxelStock.cs, VoxelSimulator.cs; src/CncStudio.Core/Rendering/LatheSolidRenderer.cs; src/CncStudio.Core/Scene/SceneMeshes.cs, VoxelMesh.cs; src/CncStudio.Web/MainView.Sim3D.cs; tests/CncStudio.Core.Tests/CoresPorFerramentaTests.cs (novo); docs/tarefas/SIM-COR-01.md

**Testes:**
- Aprovados: CncStudio.Core.Tests completo uma vez, 2.406 aprovados, 2 pulados (já pulados no dev). Filtros por fatia: torno/cena 109, voxel 30.
- Reprovados: nenhum
- Não executados: Step.Tests (não mexi em Step); suíte completa de novo (fica com a Prévia).
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum. Novos (5): barra guarda o T do externo e do furo; peça do torno no modo técnico tem a cor de cada T; simulação do torno pinta pelo T e voltar não troca as cores; voxel guarda e pinta pelo T; voxel voltar e avançar mantém as cores.

**Limitações e pendências:**
- Não vi a T1 colorida na tela: na web a simulação pede conta e não usei login nesta rodada; o 3D do desktop sai em branco no Linux sem tela. O Igor confere na Prévia com a conta e no .exe.
- O desenho 2D do torno feito por CPU (`LatheSolidRenderer.Render`) continua com as cores fixas de antes; só o 3D usa a paleta.
- Acima de T255, o 4º eixo/3+2 pinta como T255.

**Como validar:**
1. Prévia (dev ou ramo), Code com conta, abrir tests/pecas-teste/T1/T1.nc, Gráfico → 3D.
2. Tocar na paleta: aparece a legenda T1, T2…; rodar até o fim: cada ferramenta numa cor.
3. Voltar uns passos e avançar de novo: as cores ficam iguais.
4. Desligar a paleta: a peça volta ao cinza de antes.
5. No .exe: uma peça de 4º eixo ou 3+2 com "Modo técnico" marcado, cada ferramenta numa cor.
