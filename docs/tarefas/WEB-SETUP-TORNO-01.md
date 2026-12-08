# Ficha WEB-SETUP-TORNO-01: setup do torno na web com a barra deitada e o comprimento preso
Tamanho: P · Modelo: Opus
Base: origin/dev em 9eafbc2 · Ramo: claude/project-thread-qzmckj (sessão na nuvem) · Pasta: nuvem
Objetivo: o setup do torno na web desenha a barra deitada no eixo Z (hoje usa o desenho da fresa, em pé) e deixa informar o comprimento preso na placa.
Ler: @src/CncStudio.Web/wwwroot/setup-ui.js, @src/CncStudio.Core/Setup/MachiningSetup.cs
Pode mexer: src/CncStudio.Web/wwwroot/setup-ui.js, teste novo
Não pode mexer: formato de arquivo (GripLength já existe no SetupFixture desde o DESK-01), G-code, arquivos protegidos
Testes autorizados a mudar: nenhum (só teste novo)
Pronto quando (o Igor na web):
1. Setup de um programa de torno: barra deitada, placa à esquerda, face e Z0 à direita, X para cima.
2. Placa de três castanhas: campo "Comprimento preso na placa"; desenho mostra preso e balanço.
3. Campo vazio não grava nada; o 3D usa a medida quando informada.
Decisões já tomadas: imagens de referência aprovadas pelo Igor em 06/12 (com o pedido de informar o comprimento preso).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
