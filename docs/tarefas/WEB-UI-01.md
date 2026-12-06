# Ficha WEB-UI-01: Code web no celular, menus e cores por ferramenta
Tamanho: P · Modelo: Opus
Base: origin/dev em 3bdd1cb · Ramo: claude/project-thread-qzmckj (sessão na nuvem) · Pasta: nuvem
Objetivo: deixar o Code web mais fácil no celular e achar as opções nos menus, seguindo a imagem de referência aprovada pelo Igor em 06/12.
Ler: @src/CncStudio.Web/MainView.axaml, @src/CncStudio.Web/MainView.Sim3D.cs, @src/CncStudio.Core/Scene/SceneCamera.cs
Pode mexer: src/CncStudio.Web/MainView*.cs, src/CncStudio.Web/MainView.axaml, src/CncStudio.Core/Scene/SceneCamera.cs, tests/CncStudio.Core.Tests/SimulationSceneTests.cs
Não pode mexer: arquivos protegidos; formato de arquivo; G-code; telas JS (setup-ui.js, tools-ui.js, control-panel.js)
Testes autorizados a mudar: nenhum (só teste novo)
Pronto quando (o Igor no celular e no navegador):
1. Botão "Abrir" com texto; Balão e Teclado viram botões redondos com ícone, sem cobrir linhas.
2. Menu ☰ em blocos com título (Arquivo, Ferramentas do programa, Conta); menu Ver em blocos (Gráfico, 3D, Código, Aparência).
3. Na fresa, botão de paleta no 3D liga "Cores por ferramenta" e mostra a legenda T1…Tn embaixo do 3D.
4. "Ajustar" no 3D enquadra a peça inteira com o celular em pé.
5. No celular o código quebra linhas longas (pode desligar no menu Ver).
Decisões já tomadas: 3D continua voltando ao começo ao trocar de modo (Igor não pediu mudança). Torno sem cores por ferramenta até SIM-COR-01.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
