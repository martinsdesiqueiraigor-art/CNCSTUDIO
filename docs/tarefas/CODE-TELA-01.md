# Ficha CODE-TELA-01: painel Posição ao vivo e móvel, botões da vista dentro do gráfico
Tamanho: M · Modelo: Opus 5.6 no plano e na execução
Base: origin/dev em 2033174 · Ramo: claude/project-thread-ng6pw8
Objetivo: o painel Posição mostra onde a ferramenta está, pode ser movido e aumentado, e os botões da vista ficam no gráfico.
Imagem aprovada pelo Igor em 31/12: `docs/mockups/CODE-TELA-01.png`. "Sim, tudo" na conversa.
Pode mexer: `src/CncStudio.Core/Panel/ControlPanel.cs`, `src/CncStudio.App/Graphics/`, `MainWindow.axaml`, `MainWindow.Strip.cs`, `MainWindow.Ribbon.cs`, `AppSettings.cs` (3 campos opcionais), testes novos e documentos.
Não pode mexer: simulação, G-code, CAM, Assist, Code web.
Testes autorizados a mudar: nenhum.

## O defeito, provado
O painel recebia só o número do movimento. No play e na pausa, X, Y, Z e FALTA ficavam no começo do movimento, e linha, avanço e ferramenta eram os do movimento anterior. Exemplo: painel em X -20,000 com a ferramenta em X -1,570. Igual em G54, G55, G57 e G505, com a peça girada ou não.

## Fatias
1. **Ao vivo:** no meio de um movimento, a posição é a da ferramenta, FALTA é até o fim dele, e linha, G, avanço e ferramenta são os dele. Parado no fim de um movimento, igual a antes.
2. **Móvel:** arrasta pelo título, aumenta pelo canto com os números juntos, não sai do gráfico, guarda posição e tamanho, dois cliques no título voltam ao padrão.
3. **Barra no gráfico:** modo, vistas, Ajustar, medir, Cotas, Trajetória, Rápidos, Ferramenta e Mostrar flutuam no gráfico. Setup e Estatísticas no cabeçalho. No Simular a faixa some; na Dividida fica só sobre o editor. Sem espaço, os botões encolhem até só ícones. Cubo de vistas do CAM no 3D.

Pronto quando (o Igor no .exe):
1. No play a 1×, X, Y, Z e FALTA correm junto com a ferramenta.
2. O painel arrasta, aumenta e reabre onde ficou.
3. Simular e Dividida mostram os botões dentro do gráfico, em 1280×720 também.

## Como trabalhar
- Compilar só o projeto mexido e rodar só a classe da área. No fim, a suíte do Core uma vez, com o teste mestre.
- Teste existente não muda. Um commit por fatia. PR rascunho para o `dev`, sem merge.
- Volta em `docs/tarefas/CODE-TELA-01-volta.md`.
