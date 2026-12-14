# Ficha WEB-GRAFICO-02: Setup escrito e botões soltos sobre o gráfico (Code web)
Tamanho: M · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 85a936a (com o PR 280 por cima, se já tiver entrado) · Ramo: ajuste-WEB-GRAFICO-02 · Pasta: C:\Projetos\_worktrees\WEB-GRAFICO-02
Objetivo: no celular, o gráfico ganha altura e o Setup fica fácil de achar: Setup vira botão escrito, e Setup, Ajustar e as vistas ficam soltos sobre o gráfico, como o Cotas.
Ler: @src/CncStudio.Web/MainView.axaml (GraphHeader, ShortcutBar) · @src/CncStudio.Web/wwwroot/scene3d.js (botão Cotas, barra flutuante) · @src/CncStudio.Web/MainView.axaml.cs (ApplyLandscape, RebuildShortcuts)
Pode mexer: `src/CncStudio.Web/` (menos os arquivos protegidos).
Não pode mexer: Core, desktop, G-code, formato de arquivo.
Testes autorizados a mudar: nenhum.
Referência de tela: project files `web-grafico-02/referencia-grafico-e-editar.png` (aprovada pelo Igor em 11/12). O CIMCO que ele enviou (`web-grafico-02/cimco-edit-enviado-pelo-igor.png`) serve só de ideia, sem copiar o visual.

Pronto quando (o Igor no celular, prévia do dev):
1. Em pé, no Simular, a barra de cima do gráfico some. Fica só uma linha com 2D/3D e os atalhos 📌.
2. Setup (escrito, em laranja), Ajustar e as 3 vistas ficam soltos no canto direito do gráfico, abaixo do Cotas, no 2D e no 3D.
3. Cores por ferramenta passa a ser um atalho 📌 (de fábrica ligado) e não um ícone fixo.
4. Deitado, a coluna da direita tem só 2D/3D e cabe mesmo com a barra do Chrome aparecendo. Os outros botões ficam soltos sobre o gráfico.
5. O Ajustar enquadra a peça deixando livre o canto dos botões.
6. No PC (1280×720) nada muda.

Decisões já tomadas (Igor, 11/12): o Setup é escrito, nunca ícone (o ícone era o mesmo cubo da vista isométrica). Os botões ficam soltos como o Cotas. A imagem foi aprovada.

## Fatias
**S1 Setup escrito (P).** O `SetupButton` passa a mostrar o texto "Setup", em todos os tamanhos de tela. O `IconSetup` sai, porque era igual ao `IconViewIso`.
**S2 Botões soltos no 3D (M).** No `scene3d.js`, uma coluna de botões no canto direito, abaixo do Cotas: Setup, Ajustar e as vistas (iso, cima, frente; no 4º eixo também a do eixo). Eles chamam o C# pelos mesmos comandos de hoje (como a barra flutuante faz com `onSimBar`). A vista escolhida fica marcada.
**S3 Botões soltos no 2D (P).** No 2D o gráfico é do Avalonia: os mesmos botões ficam num painel por cima do `Backplot`, no mesmo canto e com o mesmo visual. O `FitPadding` passa a reservar esse canto.
**S4 Barra do gráfico no celular (P).** No celular o `GraphHeader` some. 2D/3D vai para a linha dos atalhos. Cores por ferramenta entra nos atalhos de fábrica (`colors,rapids,tool,panel`), mas só para quem nunca mexeu nos alfinetes: um `cc.pins` já guardado é respeitado. Deitado, a coluna da direita fica só com 2D/3D.

## Riscos
- Botão sobre a peça: ficam só no canto direito, semitransparentes, e o Ajustar reserva o espaço.
- 3D e 2D têm implementações diferentes (HTML no 3D, Avalonia no 2D). É preciso conferir que ficam no mesmo lugar e com o mesmo tamanho.
- Toque no botão não pode girar o 3D. O evento não pode subir, como no Cotas.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
