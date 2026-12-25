# Ficha CAM-TELA-01: mais espaço na tela do CAM da fresa
Tamanho: M · Aprovada pelo Igor em 25/12 ("Aprovar e fazer", sobre a imagem de referência)
Base: origin/dev em ffcf999 · Ramo: ajuste-CAM-TELA-01
Objetivo: a lista de geometrias não disputa mais espaço com as operações, e a vista 3D ganha altura em 1280×720.
Pode mexer: `JobView*`, `CamTree*`, `CamShell`, `CamTimeline`, `AvisosConsole`, `CamView`, `AppSettings`, a ligação em `MainWindow`, e no torno só o botão Expandir (`LatheJobView.Tree.cs`).
Não pode mexer: Core, G-code, formato do trabalho, 3D, Code, o resto do torno.
Testes autorizados a mudar: nenhum.
Programas de referência: nenhum muda.

## O que muda
- **Árvore em duas partes:** em cima, peça, ferramentas, valores iniciais e fixação (bruto e origem); embaixo, só as operações e os grupos. Cada parte rola sozinha. A divisória se arrasta (duplo clique volta ao padrão) e a parte de cima recolhe pelo título; as duas escolhas ficam nas preferências do app.
- **Geometria usada:** escolher uma operação marca em azul, em cima, as geometrias ou contornos dela, com "op. N". Com a peça aberta, a lista vai até a primeira.
- **Recolher e Expandir:** cada parte tem os seus e valem para tudo o que há nela. Hoje só mexem nas pastas de "Novo grupo". No torno, o mesmo conserto na árvore inteira.
- **Faixa:** uma linha, sem os nomes dos grupos; cabe em 1280 sem rolar e nenhum botão sai.
- **Tempo:** uma linha; faixa estreita mostra só o número da operação.
- **Avisos:** abrem recolhidos, em uma linha. Erro grave aparece nela, com a operação e o texto.

## Fatias
1. Árvore em duas partes, geometria usada e botões Expandir.
2. Faixa em uma linha.
3. Tempo e avisos em uma linha.
4. Conferência: fotos com a F1 em 1280×720 e relatório.

## Fora
Torno com a tela nova (ficha própria). Parede externa do cilindro listada como "Pino" (sem decisão).

## Pronto quando (Windows)
1. F1 com a peça toda aberta: as operações continuam à vista embaixo, e cada parte rola sozinha.
2. A divisória e o recolhido voltam iguais depois de fechar e abrir o programa.
3. Expandir abre ferramentas e operações 1 e 2; Recolher fecha.
4. Em 1280×720 a faixa cabe em uma linha e a vista 3D fica com uns 480 px de altura.
5. Com erro grave e os avisos recolhidos, o erro aparece na linha.
