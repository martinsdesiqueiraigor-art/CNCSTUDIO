# Ficha SIM-COR-01: cores por ferramenta no torno, 4º eixo e 3+2
Tamanho: M · Modelo: Opus
Base: origin/dev em 05751e1 · Ramo: claude/project-thread-qzmckj (sessão na nuvem) · Pasta: nuvem
Objetivo: no modo técnico, o corte sai com a cor da ferramenta que cortou também no torno, no 4º eixo e no 3+2 (hoje só na fresa de 3 eixos).
Ler: @src/CncStudio.Core/Simulation/TurningStock.cs, @src/CncStudio.Core/Simulation/VoxelStock.cs, @src/CncStudio.Core/Scene/VoxelMesh.cs
Pode mexer: src/CncStudio.Core/Simulation/{TurningStock,TurningSimulator,VoxelStock,VoxelSimulator}.cs, src/CncStudio.Core/Rendering/LatheSolidRenderer.cs, src/CncStudio.Core/Scene/{SceneMeshes,VoxelMesh}.cs, src/CncStudio.Web/MainView.Sim3D.cs, teste novo
Não pode mexer: G-code, formato de arquivo, arquivos protegidos
Testes autorizados a mudar: nenhum (só teste novo)
Pronto quando (o Igor na web e no .exe):
1. T1 no 3D com modo técnico: cada ferramenta corta numa cor; a legenda T1, T2… aparece no torno.
2. Peça de 4º eixo ou 3+2 no modo técnico: cada ferramenta numa cor.
3. Voltar e avançar a simulação não troca as cores.
4. Fora do modo técnico tudo fica como antes.
Decisões já tomadas: plano aprovado pelo Igor em 06/12 (torno e 4º eixo, duas fatias).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
