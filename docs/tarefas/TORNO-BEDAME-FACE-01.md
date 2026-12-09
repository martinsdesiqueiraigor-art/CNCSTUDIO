# Ficha TORNO-BEDAME-FACE-01: bedame de face como tipo próprio (banco, simulação e CAM)
Tamanho: G · Modelo: Opus
Base: origin/dev em cc6c98a · Ramo: claude/bedame-face-01 (nuvem; PR próprio, separado do CAM-NOVO-01)
Objetivo: o canal de face da T1 deixa de acusar "G00 no material", porque o bedame de face passa a existir como tipo e a simulação corta com a lâmina axial.
Ler: @src/CncStudio.Core/Cam/ToolBank.cs @src/CncStudio.Core/Scene/LatheToolShape.cs @src/CncStudio.Core/Simulation/TurningStock.cs
Pode mexer: `src/CncStudio.Core/Cam/` (tipos do banco, aviso do canal de face), `src/CncStudio.Core/Setup/MachiningSetup.cs` (ToolKind), `src/CncStudio.Core/Scene/` (forma e malha), `src/CncStudio.Core/Simulation/` (corte do torno), `src/CncStudio.App/` (listas de tipo, desenho 2D), `src/CncStudio.Web/wwwroot/` (listas de tipo e desenho), `tests/pecas-teste/T1/`, testes do Core.
Não pode mexer: G-code do canal de face (movimentos), os 8 G-codes do `CamJobGoldenTests`.
Testes autorizados a mudar (Igor, fio do projeto, 09/12): `tests/pecas-teste/T1/T1.nc`, `T1.casillas-ferramentas`, `T1.casillas-job` (se a cópia da ferramenta mudar) e os testes da T1 que conferem o tipo do T8 e o alerta (`T1Tests`, `T1CodeTests`, `T1Sim`, `WebFerrIso01Tests` se citarem o T8).
Pronto quando (o Igor no .exe e na prévia):
1. Banco de torno: tipo novo "Bedame de face" (código `bedame-face`), com largura L, como os outros bedames. Banco antigo abre igual.
2. T1: linha `(FERRAMENTA T8 BEDAME-FACE L3 ...)`, simula sem "G00 no material" no .exe e na web, e o 3D mostra o canal anelar Ø21–27 na face (o furo Ø18 continua inteiro).
3. Canal de face com bedame externo ou interno: o console mostra "Conferir: o canal de face usa bedame radial; use um bedame de face".

## Plano por fatia
- **S1 Tipo (Core + listas):** `BankToolType.PartFace` = `bedame-face` (só torno), `ToolKind.PartFace` = `bedame-face`, `IsParting`/`IsLathe` incluem; nomes "Bedame de face" no banco do .exe, no setup do .exe e da web (`tools-ui.js`, `tool-drawing.js`). Desenho: lâmina deitada (paralela a Z), aresta de corte na ponta. Testes: código ↔ tipo, cabeçalho FERRAMENTA lido e escrito, banco antigo.
- **S2 Simulação (Core, .exe e web):** a fatia do torno ganha um vão anelar opcional (um por fatia: raio de dentro e de fora). O bedame de face corta o anel `[X/2 − L, X/2]` na ponta em Z, sem largura em Z. Quando o anel encosta no externo ou no furo, vira corte normal. Rápido que entra em material do anel ou da fatia conta como colisão, como hoje. Malha 3D e desenho 2D desenham o vão. Testes: canal de face Ø21–27 numa barra com furo Ø18; rápido dentro do canal já aberto não acusa; rápido na face sem canal acusa.
- **S3 CAM:** canal de face com ferramenta do banco que não é bedame de face → "Conferir" no console (não bloqueia gerar; trabalho antigo abre e gera igual). A largura vem do L do bedame de face, como já vem nos outros bedames.
- **S4 T1:** T8 vira `bedame-face` em `T1Part.Bank()`, regrava `T1.casillas-ferramentas`, `T1.nc` (só a linha FERRAMENTA T8) com `T1_REGRAVAR=1`; T1 simulada: 0 G00 no material. Roteiro `docs/testes/T1-roteiro.md`.

## Decisões já tomadas
- Um vão por fatia basta (canal de face de um só anel em cada Z). Dois canais de face no mesmo Z ficam como limitação na Volta.
- A simulação continua sendo verificação, nunca garantia.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
