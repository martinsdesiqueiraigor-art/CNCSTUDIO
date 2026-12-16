# Ficha WEB-SIM-BARRA-01: vista lateral, 2D/3D no gráfico e barra da simulação suspensa
Tamanho: M · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em e322ca7 · Ramo: ajuste-WEB-SIM-BARRA-01 · Pasta: C:\Projetos\_worktrees\WEB-SIM-BARRA-01
Objetivo: no Code web (celular e PC), ganhar altura no gráfico da simulação: vista Lateral nova, seletor 2D/3D dentro do gráfico e a barra de controle da simulação de volta como barra suspensa que se arrasta e gruda na borda.
Ler: @src/CncStudio.Web/MainView.GraphTools.cs · @src/CncStudio.Web/wwwroot/scene3d.js (barra antiga `ensureSimBar`, ~linha 459-640) · @src/CncStudio.Web/MainView.axaml (faixa `GraphHeader` ~linha 366 e `SimFooter` ~linha 420)
Pode mexer: @src/CncStudio.Web/ (exceto arquivos protegidos) · testes da web em tests/CncStudio.Core.Tests que cobrem o que mudou
Não pode mexer: src/CncStudio.Core (a vista lateral já existe lá: `SceneView.Side` e `ViewCamera.Side`), versão desktop (src/CncStudio.App), account.js, manifest.webmanifest, service-worker.js, PlatformModules.cs
Testes autorizados a mudar: nenhum (nenhum teste cita hoje `SimFooter`, `Mode2DButton` ou a barra; se algum quebrar, parar e perguntar)

Referência aprovada pelo Igor em 16/12 (project files `vistas-barra-01/`): `referencia-celular.png` (3 telas em pé) e `referencia-pc-1280x720.png`. Fonte HTML em `vistas-barra-01/fonte/`.

## Fatias
**S1 · Vista Lateral.** 4º botão de vista na coluna da direita, depois de Frontal, no mesmo estilo (ícone: retângulo com a faixa cheia à direita), id `side`, dica "Vista lateral (YZ)". Fresa: `SceneView.Side` no 3D e `ViewCamera.Side` no 2D. Torno: só no 3D (como as outras vistas), olhando a face da peça pelo eixo. O botão do eixo rotativo (`axis`), quando aparece, vem depois do Lateral. A escolha entra no mesmo lugar onde a vista já é guardada.

**S2 · 2D | 3D dentro do gráfico.** A faixa `GraphHeader` acima do gráfico some no celular e no PC. O seletor 2D | 3D vira o primeiro item da coluna da direita, em cima do Cotas (ou em cima do Setup quando não há Cotas), no 2D e no 3D, com o mesmo visual dos outros botões (escolhido em laranja). Se o "2D + 3D" aparece hoje em alguma largura, ele continua no mesmo seletor. No 2D as vistas continuam escondidas no torno, como hoje.

**S3 · Barra suspensa.** A faixa `SimFooter` sai. No lugar, uma barra suspensa dentro do gráfico, com borda laranja, igual no 2D (painel do Avalonia por cima do backplot) e no 3D (HTML no div do three.js, reaproveitando `ensureSimBar`):
- linha 1: alça ⠿, |◀ ◀ ▶ ▶ ▶|, 👁 Visual, velocidade (1/s) e ▾ recolher; no PC a linha do tempo fica nesta mesma linha;
- linha 2 (celular): linha do tempo com as marcas ▼ das trocas de ferramenta e "passo/total";
- linha 3: status compacto numa linha (posição, T, G, tempo e ✓ sem problemas ou ⚠ N). Tocar no ⚠ faz o mesmo que o botão "⚠ N G00" de hoje; o ⌄ abre o status completo num balão acima da barra (o texto de duas linhas de hoje).
- Arrastar pela alça move a barra; ao soltar ela **gruda na borda mais perto, embaixo ou em cima** (decisão do Igor 16/12). Abre embaixo na primeira vez; a borda fica guardada (`localStorage`, a chave que `barEdge` já usa). Toque simples na alça troca embaixo ↔ em cima. Em cima, a barra não cobre a coluna de botões da direita.
- ▾ recolhe a barra numa pílula pequena (alça, play, passo/total, ⌄ e ▴ para abrir de novo); o estado recolhido também fica guardado.

**S4 · Conferência.** Fotos em 412×915 (em pé, Simular 3D, 3D com Lateral, 2D), 915×412 (deitado) e 1280×720 (PC, Simular e Dividida), comparadas com as referências. Peça-teste T1 e F1 abrindo no Simular com a barra.

Pronto quando (o Igor no celular e no PC, prévia dev):
1. O botão Lateral mostra a peça de lado na fresa e pela face no torno (3D).
2. Não há mais a faixa do 2D/3D em cima; o 2D | 3D fica em cima do Cotas e troca o modo.
3. Não há mais a faixa de baixo; a barra suspensa toca, passa, volta, muda a velocidade e mostra o status em uma linha.
4. Arrastar a barra para cima ela gruda em cima; fechar e abrir de novo ela volta lá. Recolher e abrir funcionam.
5. PC 1280×720 igual à `referencia-pc-1280x720.png`.

Decisões já tomadas (Igor, 16/12): imagens aprovadas; 2D|3D no canto direito em cima do Cotas; barra gruda na borda mais perto. Decisão técnica desta ficha: só bordas de baixo e de cima (esquerda/direita da barra antiga ficam de fora para não brigar com a coluna de botões).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Fotos do celular em 412×915 (em pé) e 915×412 (deitado), comparadas com as referências.
- Volta em `docs/tarefas/WEB-SIM-BARRA-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
