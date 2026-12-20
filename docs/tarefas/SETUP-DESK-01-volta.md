# Volta SETUP-DESK-01: Setup de Usinagem do .exe ao lado do programa

Base: `origin/dev` em f2f3d6f · Ramo: `claude/project-thread-4nea30` · PR 313 (rascunho) · Igor aprovou as imagens v2 e mandou começar em 19/12 ("Pode Merge e pode começar setup-desk-01"; "Pode continuar" em 20/12).

## O que mudou, por fatia
- **S0** (cc79afb): `docs/tarefas/SETUP-DESK-01-plano.md`, mapa do Setup web (setup-ui.js, tools-ui.js, tool-drawing.js) para o desktop.
- **S1** (8d56fad): Core `Scene/ToolSketch.cs`, desenho 2D da ferramenta (fresa, broca, toroidal, esférica, torno externo/interno, bedames, rosca) a partir do `SetupTool`, com papéis de cor e cotas. 14 testes (`ToolSketchTests`).
- **S2** (e2a2477): o Setup abre no lugar do gráfico, ao lado do editor (imagens 14–16). Abas 01 Bruto, 02 Fixação, 03 Posição, 04 Ferramentas com resumo; desenho com cotas (cadeado = do programa, laranja = editável, "?" = vazio); campos à direita; Cancelar / Salvar / Salvar e simular; Esc fecha. Passo Bruto porta o antigo `StockDialog` ("Do programa" / "Outro bruto", "Automático" / "Informado"). A simulação pausa com o Setup aberto e "Salvar e simular" dá play depois da análise nova.
- **S3** (501f440): Fixação (fresa: Sem/Morsa/Grampo/Placa; torno: Sem fixação/Placa 3 castanhas, comprimento preso opcional = estimado, contraponto) e Posição (zeros G54–G59 com a linha, "Ajustar à trajetória"). Fixação posicionada como no web (centrada no bruto, topo no fundo dele). Desenho da placa, castanhas, "preso", "balanço", morsa, grampo, rotação.
- **S4** (1fb849a): Ferramentas: lista que junta as do setup e os T do programa (cabeçalho do CAM), campos por tipo como no web (listas ISO de forma/tamanho/raio/κ, rosca com pastilha e suporte do catálogo, bedame com largura e raio, fresa com Ø, R, ângulo, Lc, porta-ferramenta), desenho ao vivo (`ToolDrawing`) com "Geometria OK" ou o problema, mesmas regras do Salvar do web. Porta-ferramenta da última fresa vira padrão (como o web). **Ø10 corrigido**: na configuração da máquina a fresa sem medida própria começa com Ø vazio (era 10, `MachineSettingsDialog.axaml.cs`), e não é gravada enquanto o Ø estiver vazio.
- **S5** (f43e2b3):
  - Core `Setup/SetupReview.cs`: conferência da barra na placa (Ø do corpo e abertura das castanhas), do corte até a frente da castanha (folga mínima 2 mm, mesma estimativa do "preso" do desenho), do bruto na morsa (abertura = Y do bruto, altura acima do mordente), do corte abaixo do mordente fora da abertura e do corte abaixo do fundo do bruto (fresa). Cada aviso traz a linha do programa.
  - Faixa **Conferência** acima do rodapé (problema primeiro, duas linhas à vista; o resto rola), mais "N ferramentas com geometria OK" ou a primeira com problema.
  - Editor: com o Setup aberto, as linhas que ele lê ficam com fundo laranja e etiqueta "→ bruto", "→ zero", "→ Tn". Ir a uma dessas linhas (clique ou teclado) abre o passo e escolhe a ferramenta.
  - Botão **Gravar no programa**: escreve o mesmo cabeçalho do web (`ProgramSetupHeader.Write`) numa operação só do Desfazer. Ferramenta com problema (ou do programa sem tipo) trava, com o motivo no rodapé.
  - `ProgramSetupHeader.Write` (Core, vale também para o web): a linha BRUTO/FERRAMENTA antiga que diz o mesmo que a nova fica como estava (o "DIR REF PONTA" e o "SUP" do CAM não se perdem); o suporte do bedame e o ângulo da rosca (A60) agora também são escritos. Gravar o T1 sem mexer só acrescenta a linha da marca.
  - Desenho da fresa encolhe as folgas das cotas quando a área fica baixa (1280×720 com a faixa).

## Conferido (Linux, app sem tela)
- Compilação do App sem erro nem aviso.
- Suíte do Core: 2.849 passaram, 2 ignorados (os de antes), com o `CamJobGoldenTests` (8 G-codes iguais). Classe nova `SetupReviewTests` (15) e `ToolSketchTests` (14).
- T1 (fotos `s5-fotos/`): linhas 5 zero, 7 bruto, 8–16 T1–T9 marcadas; placa Ø160, castanhas Ø50, preso 13 → "Barra Ø50 cabe na placa Ø160" e "Corte em Z-73: 3 mm da castanha"; preso 20 → "entra 4 mm na castanha (linha 182)"; castanhas Ø40 → "não entra". Linha 11 abre Ferramentas com a T4; linha 5 abre Posição; linha 7 abre Bruto. Gravar com T5/T6 sem Lc trava; com Lc grava (só a marca nova, 203 → 204 linhas); gravar de novo não muda nada; **um Ctrl+Z volta ao texto original**.
- F1: morsa 94 × 20 em 160 × 150 × 40 → "Bruto cabe na morsa", "Bruto 22 mm acima do mordente", **"Corte em Z-40 fora da abertura, 20 mm abaixo do mordente (linha 135)"** (o contorno de fora desce até o fundo: com a morsa apertando os 94 mm do Y o mordente bate; é verdade para essa fixação) e "Corte em Z-43,7 passa 3,7 mm do fundo do bruto (linha 6310): confira o apoio" (furo passante). Abertura 80 → "Bruto (Y 94) maior que a abertura 80". Gravar pede o tipo da T5.
- Fotos de F1 e T1, os quatro passos e a simulação depois de salvar, em 1280×720 e 1920×1080 (`s6-fotos/`). Em 1920 o desenho fica lado a lado (planta e frente) e a lista de ferramentas tem folga.
- Script das fotos: project files `setup-desk-01/script/`.

## Não deu para conferir
- 3D do setup ("Cotas | 3D": o botão 3D fica desligado, depende do OpenGL do Windows) e o .exe no Windows.
- Tema claro (só o escuro foi fotografado).
- Clique de mouse de verdade nas cotas e nas linhas (no teste foi pelo código e pelo cursor).

## Testes alterados
Nenhum teste existente mudou. Novos: `ToolSketchTests`, `SetupReviewTests`.

## Diferenças da ficha e decisões pendentes
- A cota é editada pelo campo (clique na cota leva ao campo), não no próprio desenho.
- O arquivo `Dialogs/StockDialog.axaml(.cs)` ficou sem uso (o Setup o substitui); não foi apagado (apagar arquivo só com ordem do Igor).
- A conferência é por pontos do percurso (centro da ferramenta), sem o raio da ferramenta nem o suporte; morsa girada não confere a abertura. É verificação, não garantia.
- Achado F1: a T5 "FRESA-V" do cabeçalho não tem tipo no setup (nem no web), então "Gravar no programa" no F1 pede o tipo e não há fresa em V para escolher. Ficha própria, se o Igor quiser (tipo fresa V/chanfro no setup).
- Achado antigo do Core, sem mudança: `SetupBinding.OverrideNote` descreve o bruto do programa do torno como "face em Z 0" e o tubo como "Ø50".
- No torno, as brocas do programa (T5/T6 do T1) pedem Ø, comprimento de corte e porta-ferramenta para salvar, como no web.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
