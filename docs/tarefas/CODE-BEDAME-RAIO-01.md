# Ficha CODE-BEDAME-RAIO-01: bedame com raio de canto (bedame esférico)
Tamanho: G (simulação do que a máquina faz + cabeçalho do programa) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 868c71e · Ramo: ajuste-CODE-BEDAME-RAIO-01 · Pasta: C:\Projetos\_worktrees\CODE-BEDAME-RAIO-01
Objetivo: cadastrar, desenhar e simular bedame com raio nos cantos (ex.: largura 3 com R1,5 = ponta toda redonda), no Code web e no .exe.
Ler: @src/CncStudio.Core/Scene/LatheToolShape.cs · @src/CncStudio.Core/Setup/ProgramSetupHeader.cs · @src/CncStudio.Web/wwwroot/tools-ui.js
Pode mexer: `src/CncStudio.Core/Scene/LatheToolShape.cs`, `src/CncStudio.Core/Scene/SceneMeshes.cs`, `src/CncStudio.Core/Simulation/` (só o corte do bedame), `src/CncStudio.Core/Setup/` (validação e cabeçalho), `src/CncStudio.Core/Cam/ToolBank.cs` e `CamHandoffProgram.cs` (só o R do bedame no banco e na linha FERRAMENTA), `src/CncStudio.Web/wwwroot/tools-ui.js`, `tool-drawing.js`, testes novos, `samples/` (um exemplo).
Não pode mexer: geração de G-code do CAM (canal e sangria continuam iguais), T1.nc, os 8 G-codes de referência.
Testes autorizados a mudar: nenhum.
Pronto quando (o Igor no celular e depois no .exe):
1. No setup, bedame externo, interno e de face têm "Raio do canto (mm)", de 0 até metade da largura; 0 ou vazio = canto vivo (como hoje).
2. O desenho do bedame (2D do cadastro e 3D da simulação) mostra os cantos redondos; com R = L/2 a ponta fica um semicírculo.
3. A simulação corta com o contorno redondo: canal de bedame L3 R1,5 sai com fundo redondo; um perfil feito com ele (G01/G02 com o bedame) sai liso, sem degrau.
4. O cabeçalho lê e escreve o raio: `(FERRAMENTA T3 BEDAME-EXTERNO L3 R1.5 ...)`; programa antigo sem R continua igual.
5. F1 e T1 simulam como antes (T1 não tem bedame com raio).
Decisões já tomadas: a referência (zero) do bedame segue a escolha do Igor no cartão de 14/12 (canto do lado da placa ou REF do cabeçalho); com raio, o ponto programado é o mesmo canto teórico (encontro das retas), como no cadastro da pastilha "ponta teórica".

## Fatias
- S1 Core, forma: `LatheToolShape.Parting`/`FaceParting` com os dois cantos da frente arredondados (arco em segmentos de até 5°), raio limitado a L/2. Polígono continua convexo.
- S2 Core, corte: bedame com raio passa a cortar pela varredura da pastilha (o mesmo caminho do torneamento da CODE-TORNO-01, `CuttingInsert`), não mais pela faixa reta (`CutSpec`). Sem raio: corte igual ao de hoje. Testes: canal L3 R1,5 com fundo em arco (raio medido nas fatias ±0,05); mergulho em X igual ao de hoje no centro.
- S3 Cabeçalho e banco: R do bedame no `ProgramSetupHeader` (ler e escrever) e no banco do torno (`NoseRadius` aceito no bedame, até L/2, mensagem de erro em pt-BR). Teste de ida e volta do cabeçalho.
- S4 Tela web: campo "Raio do canto (mm)" no cadastro do bedame (mesmo estilo do "Raio da ponta" da pastilha), validação 0 a L/2, nome na lista "T3 · Bedame externo L3 R1,5". Imagem de referência aprovada pelo Igor antes do código (fotos 1280×720 e celular).
- S5 Exemplo e peças: programa curto em `samples/` com canal de bedame R1,5; F1 e T1 pelo roteiro; fotos antes/depois.

## Fora desta ficha (ficha própria, se o Igor quiser)
- CAM do desktop gerar canal ou perfil com bedame de raio (compensação do raio no bedame).
- Avisos de "aresta de trás" específicos para bedame com raio.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
