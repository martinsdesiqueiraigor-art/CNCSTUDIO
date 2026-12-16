# Ficha CODE-ROSCA-01: ferramenta de rosca externa e interna com suporte e pastilha reais
Tamanho: G (banco de ferramentas e cabeçalho do programa mudam) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em b89c7d4 · Ramo: ajuste-CODE-ROSCA-01 · Pasta: C:\Projetos\_worktrees\CODE-ROSCA-01
Objetivo: cadastrar a rosca externa (SER) e a interna (barra SNR) por listas de pastilha e suporte, e desenhar as duas no 2D e no 3D com a forma real, igual à imagem aprovada.
Ler: @src/CncStudio.Core/Scene/LatheToolShape.cs · @src/CncStudio.Core/Setup/ProgramSetupHeader.cs · @src/CncStudio.Web/wwwroot/tool-drawing.js
Imagem aprovada (Igor, 16/12): arquivos do projeto `code-rosca-01/referencia-cadastro-rosca-v3.png` (fonte `code-rosca-01/fonte/cadastro3.html`).
Pode mexer: `src/CncStudio.Core/Scene/LatheToolShape.cs`, `SceneMeshes.cs` (só a ferramenta de rosca), `src/CncStudio.Core/Scene/InsertIso.cs` (códigos SER/SNR e 11/16 ER/NR), `src/CncStudio.Core/Setup/` (campos e cabeçalho da rosca), `src/CncStudio.Core/Cam/ToolBank.cs` (medidas da rosca no banco do torno), `src/CncStudio.Web/wwwroot/tools-ui.js`, `tool-drawing.js`, testes novos.
Não pode mexer: corte da simulação (continua pela ponta, como hoje: é a CODE-ROSCA-02), G-code do CAM, T1.nc, os 8 G-codes de referência.
Testes autorizados a mudar: nenhum. Se algum teste de forma (`CodeTorno02Tests`, `LatheToolTypesTests`) quebrar por causa da forma nova da rosca, parar e pedir ao Igor.
Pronto quando (o Igor no celular e depois no .exe):
1. Rosca externa e interna têm "Pastilha" (lista: externa 16ER; interna 11NR e 16NR) e "Suporte"/"Barra" (lista abaixo, mais "Outro: digitar"). A lista preenche as medidas; todas podem ser mudadas. Vazio = só a pastilha no desenho, nada suposto.
2. O 2D do cadastro e o 3D da simulação mostram a rosca como na imagem v3: externa com cabeça B 32, chanfro, degrau para o cabo 25, L1 22, pastilha triangular com dente de 60° no canto, pino, sede e calço a 10°; interna com barra redonda Ød, cabeça com rebaixo até o eixo e fim arredondado, pastilha encostada na ponta da barra, dente a f do eixo.
3. A face de cima da pastilha fica na altura do centro (como a CODE-TORNO-02) e a ponta do dente no zero da ferramenta.
4. O lado da pastilha é o da imagem v3 (espelhado em relação ao desenho de catálogo que o Igor mandou).
5. O cabeçalho lê e escreve o suporte e a pastilha: `(FERRAMENTA T4 ROSCA-EXTERNA A60 DIR REF PONTA SUP SER2525M16 16ER)`, `(FERRAMENTA T5 ROSCA-INTERNA A60 SUP SNR0016Q16 16NR)`; programa sem esses dados continua abrindo como hoje.
6. F1 e T1 simulam como antes (só o desenho da T4 da T1 muda).
Decisões já tomadas:
- Igor usa barras Ø10, 16, 25 e 32 (16/12). A lista traz só essas.
- Medidas da lista (valores típicos de catálogo, o Igor confere com o fornecedor; ficam editáveis):

| Barra | Pastilha | Ød | f | L | L1 | Dmin |
|---|---|---|---|---|---|---|
| SNR0010K11 | 11NR | 10 | 7 | 125 | 15 | 13 |
| SNR0016Q16 | 16NR | 16 | 11 | 180 | 25 | 20 |
| SNR0025S16 | 16NR | 25 | 17 | 250 | 32 | 30 |
| SNR0032T16 | 16NR | 32 | 22 | 300 | 40 | 40 |

| Suporte | Pastilha | Cabo | L | L1 | B |
|---|---|---|---|---|---|
| SER2525M16 | 16ER | 25 | 150 | 22 | 32 |
| SER2020K16 | 16ER | 20 | 125 | 20 | 25 |

- Pastilha 16 = aresta 16,5 (IC 9,525); 11 = aresta 11 (IC 6,35). Espessura 3,5.
- A inclinação de 1° da hélice não entra no desenho.

## Fatias
- S1 Core, forma: `LatheToolShape.Thread` passa a receber pastilha e suporte; pastilha triangular com dente 60° no canto (bissetriz radial), cabeça/cabo da SER e barra SNR com rebaixo, como na imagem v3. Portão: foto do 3D no celular (vista de cima e de frente) para o Igor confirmar o lado antes da S2.
- S2 Core, dados: medidas da rosca no `SetupTool` e no banco do torno (`ToolBank`), lista de SER/SNR em `InsertIso`, cabeçalho `ProgramSetupHeader` lendo e escrevendo `SUP` e a pastilha. Testes de ida e volta do cabeçalho e do banco.
- S3 Tela web: campos "Pastilha", "Suporte"/"Barra" e as medidas no cadastro (`tools-ui.js`), desenho 2D (`tool-drawing.js`) igual ao do Core. Fotos 1280×720 e celular comparadas com a imagem v3.
- S4 Peças: T1 pelo roteiro (T4 com SER2525M16 do cabeçalho), F1 sem mudança; fotos antes/depois.

## Fora desta ficha (CODE-ROSCA-02, se o Igor quiser)
- A simulação cortar pelo perfil de 60° da pastilha (hoje a rosca sai como cilindro liso no Ø da raiz).
- Avisos: furo menor que o Dmin, barra encostando na parede, cabeça do suporte batendo no ressalto.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
