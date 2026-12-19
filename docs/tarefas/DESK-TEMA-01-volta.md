# Volta DESK-TEMA-01: tema azul-escuro e moldura nova do Code desktop

Base: `origin/dev` em 203f208 · Ramo: `claude/project-thread-4nea30` (o mesmo das fichas, PR 312) · Igor aprovou ficha e começo em 19/12.

## O que mudou, por fatia
- **S1 Paleta** (1692d34): dicionário escuro do `App.axaml` no azul-escuro das telas aprovadas (fundo `#0D1117`, painel `#161B22`, cartão `#1C2330`, borda `#30363D`, ícones `#9CC3E6`) e papéis de cor novos (`ActionBrush` laranja, `SelectionBrush` azul, `ReadyBrush`, `PendingBrush`, `ErrorBrush`, `TextPrimary/Secondary/Muted`, `FieldBackground`). Os valores "normais" do `CmykPalette` acompanham (eles reescrevem o dicionário ao abrir). Fluent com fundo e cromado azul-escuro; destaque continua laranja. Barra de baixo do gráfico e painel de posição sem cor fixa.
- **S2 a S4** (e13dc51, num commit só porque o XAML do topo, da barra do editor e do rodapé mudou junto):
  - Topo de 56 px: "C" laranja, "Casillas Code", "v1.3.0 · teste: N dias"; abas Arquivo, Editar, Dividida, Simular, Config. (ativa em azul); "Máquina" escondida até a DESK-DNC-01; à direita a máquina que vale ("Fresa (automático)", clique = Automático/Fresa/Torno) e o círculo da conta (iniciais do e-mail, clique = Conta). Linha laranja de 2 px embaixo.
  - Modos: Dividida (editor 2/5), Editar (só o editor), Simular (editor 1/4, barra só com ícones). Guardado em `config.json` (`CodeLayout`, ausente = Dividida). F4 continua recolhendo o editor.
  - Aba Arquivo: página com Novo, Abrir, Recentes ▾, Salvar, Salvar como, Exemplos ▾, Folha de setup, Comparar e a lista dos recentes (clique abre).
  - Barra do editor: abas dos programas, chip do controle (Fanuc/Siemens/MCS), Buscar, ◂T ant., T▸ próx., Desfazer, Setup ▾ (Ferramentas e zeros…, Bruto…), Mais (Refazer, Substituir, Ir para linha, Funções NC, fonte A−/A+, Explicar, Fundo).
  - Barra do gráfico: botões Estatísticas (alterna com o gráfico; "← Voltar ao gráfico") e Setup ▾. As abas "Gráfico | Estatísticas" saíram.
  - Config.: Ferramentas e zeros da máquina…, Tema claro/escuro, Tema CMYK, Sobre e licenças.
  - Coluna de módulos sem a logo (a marca fica no topo do Code e no título de cada módulo); rodapé com Erros/Avisos em pílulas escuras.

## Onde foi cada comando de antes (conferência da tabela da ficha)
| Antes | Agora | Conferido |
|---|---|---|
| Novo, Abrir, Recentes, Salvar, Salvar como, Exemplos, Folha de setup, Comparar | Página Arquivo (atalhos iguais) | foto 03 |
| Desfazer, Procurar | Barra do editor | foto 02 |
| Refazer, Substituir, Ir para linha, Funções NC, A−/A+, Explicar, Fundo | Mais | foto 10 |
| Ferramentas, Bruto | Setup ▾ (editor e gráfico) | foto 11; clique abriu "Configuração da máquina" |
| Estatísticas, Só o gráfico | Botão Estatísticas; aba Simular + F4 | fotos 02, 05 |
| Combo Máquina | Texto no topo (mesmo combo por trás) | fotos 02, 07 |
| Combo Controle | Chip na barra do editor (mesmo combo) | foto 02 |
| Tema, CMYK, Sobre e licenças | Config. (CMYK também na coluna) | foto 12 |
| Selo da licença | Rodapé e topo | fotos 02, 07 |

## Diferenças da ficha
- **◂T e T▸ são novos** no desktop (a ficha dizia que já existiam): mesma regra do web (`EditorNavigation.ToolLine`). Conferido: T▸ foi da linha 22 para a 503 no F1.
- **"Ciclo" não entrou** na barra: hoje não há ajuda de ciclos no desktop e "Funções NC" não é ciclo; o botão entra com a DESK-CICLOS-01 (nada de botão que engana).
- **CAM continua grafite**: ele usa cores próprias (`CamColors`), fora do escopo; só a coluna de módulos ficou azul. Fica para uma ficha de tema do CAM, se o Igor quiser.
- Tema claro mantido com as cores de antes (decisão do Igor, 19/12).

## Conferido (Linux, app sem tela)
- Compilação do App sem erro nem aviso novo.
- Suíte do Core: 2.820 passaram, 2 ignorados (os de antes), com o `CamJobGoldenTests`.
- F1 e T1 abrem e simulam igual a antes: F1 0 erros, 0 avisos, 12min 29s; T1 0 erros, 0 avisos, 2min 41s, e o mesmo "1 G00 no material" da linha 27 (achado antigo, ficha própria).
- Fotos 1280×720 e uma 1920×1080 em project files `desk-tema-01/fotos/` (00 = antes). Script em `desk-tema-01/script/`.

## Não deu para conferir
- 3D (OpenGL) e a aparência real no Windows (fonte Cascadia/Consolas do editor; no Linux cai em outra fonte).
- Menus abertos por clique de verdade (no teste foram abertos pelo código).
- .exe do instalador.

## Testes alterados
Nenhum.

## Decisões pendentes
- Tema do CAM no azul-escuro (ficha própria).
