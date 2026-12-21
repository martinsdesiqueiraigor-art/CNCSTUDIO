## DESK-FAIXA-01: relatório

**Feito:**
- **S1** Faixa de 40 px por aba, com grupos rotulados (Edição, Programa, Ver, Vista, Inspeção). Os botões são os mesmos de antes, mudam de lugar conforme a aba e aparecem uma vez por tela. Saíram a 2ª linha da barra do editor e a barra de cima do gráfico.
- **S2** Rodapé: Ln/Col abre Ir para linha e o arquivo abre a pasta dele. F11 Foco esconde topo, faixa, coluna e rodapé; F11 ou Esc voltam.
- **S4** Botão "?" no topo abre a Ajuda: Atalhos (tabela única `Help/Shortcuts.cs`), Códigos G/M do controle e da máquina atuais (os textos do Explicar; Core ganhou `GCodeHelp.Entries`), Ciclos, Sobre e licença, Suporte (e-mail e pasta de registros). A busca procura em atalhos e códigos.
- **S5** F1: um G ou M no cursor abre Códigos filtrada nele. Um ciclo de torno Fanuc (G70 a G76) abre a gaveta. Sem código no cursor, abre Atalhos.
- **S7** Teclas da simulação: F5 play/pausa, F6 passo (Shift: atrás), F8 ferramenta seguinte (Shift: anterior).
- **S8** Config. virou página: Máquina, Programa, Aparência, Editor e Simulação, mais busca, o cartão "Máquina deste computador" e atalhos para Ferramentas e zeros, DNC e Conta. Máquina e Programa têm Salvar e Cancelar; o resto vale na hora.
- **Fica para o PR próprio:** S3 (layout lembrado) e o exportar/importar da S8, porque mexem no `config.json` e num formato de arquivo.

**De/para (S1, F1 em 1280×720)**
| Comando | Antes | Editar | Dividida | Simular |
|---|---|---|---|---|
| Buscar | barra do editor | Edição | Edição | Ctrl+F |
| Substituir, Ir para linha, Funções NC | ⋯ | Edição / Programa | ⋯ | atalhos |
| Desfazer, Refazer | barra / ⋯ | Edição | Edição (só ícone) | atalhos |
| ◂T, T▸, Ciclo | barra do editor | Programa | Programa | F8, F9 |
| Fonte, Explicar | ⋯ | Ver | ⋯ | — |
| Fundo colorido | ⋯ | ⋯ | ⋯ | — |
| 2D/3D, vistas, Ajustar | barra do gráfico | — | Vista | Vista |
| Medir, Cotas, Ver ▾ (agora "Mostrar ▾") | barra do gráfico | — | Inspeção | Inspeção |
| Setup ▾, Estatísticas | barra do gráfico | — | à direita | à direita |

**Arquivos:** `src/CncStudio.App/` `MainWindow.axaml`, `MainWindow.axaml.cs`, `MainWindow.Ribbon.cs`, `MainWindow.Dnc.cs`, novos `MainWindow.Strip.cs`, `MainWindow.Focus.cs`, `MainWindow.Help.cs`, `MainWindow.Config.cs`, `Help/HelpPage.cs`, `Help/Shortcuts.cs`, `Settings/ConfigPage.cs`, `Graphics/GraphicsPanel.axaml`. Core: `Editing/GCodeHelp.cs`. Teste novo: `tests/CncStudio.Core.Tests/DeskFaixa01Tests.cs`. Ficha: `docs/tarefas/DESK-FAIXA-01.md`.

**Testes:**
- Aprovados: suíte do Core uma vez no fim, 2.883 aprovados e 2 pulados (os de antes), com os 6 novos de `DeskFaixa01Tests` (texto de cada código igual ao Explicar em Fanuc fresa e torno, Siemens e MCS; G71 do torno; "Casillas Code" no lugar de "CncStudio").
- Reprovados: nenhum.
- Não executados: testes de tela (o App não tem projeto de teste); conferido por fotos sem tela.
- Teste mestre (8 G-codes): verde (dentro da suíte).
- Testes alterados: nenhum.

**Conferido sem tela (Linux, F1, 1280×720; fotos em project files `desk-faixa-01/fotos/`):** Editar, Dividida e Simular com a faixa, sem botão repetido e cabendo em 1280 (fotos 1 a 3); ⋯ da Dividida (2b); Foco (4); Ajuda › Atalhos (5); F1 na linha 6310 sobre o G83 abriu Códigos filtrada em G83 (6); Config. › Máquina (7). Script em `desk-faixa-01/script/`.

**Limitações e pendências:**
- Não deu para conferir no Linux: mouse e teclado de verdade, o .exe no Windows, o 3D (2D+3D não aparece sem OpenGL), o e-mail e a pasta abrindo no Windows.
- A janela antiga `MachineSettingsDialog` ficou sem uso (a Config. agora é página). Não apaguei: apagar arquivo é só com ordem do Igor.
- Na Simular, Buscar, Ciclo e ◂T/T▸ ficam só no teclado (Ctrl+F, F9, F8), como na imagem 3 aprovada.
- "Ver ▾" do gráfico passou a se chamar "Mostrar ▾", para não confundir com o grupo VER do Editar.

**Como validar (no .exe):**
1. Abrir o F1. Passar por Editar, Dividida e Simular: uma faixa só, nenhum botão repetido, tudo cabe em 1280×720.
2. F11: só código e gráfico. Esc volta.
3. Clicar em "?": Atalhos. Na Dividida, cursor sobre um G83 + F1: Códigos com o G83 em destaque.
4. F5 toca e pausa; F6 anda um passo; F8 pula de ferramenta, com o cursor no editor.
5. Config.: mudar o G00, Salvar, conferir o tempo estimado; Editor › fonte muda na hora; clicar no caminho do arquivo no rodapé abre a pasta.
