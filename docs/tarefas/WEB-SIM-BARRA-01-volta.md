# Volta WEB-SIM-BARRA-01: vista lateral, 2D/3D no gráfico e barra da simulação suspensa

Ficha: `docs/tarefas/WEB-SIM-BARRA-01.md` (aprovada pelo Igor em 16/12). Referências: project files `vistas-barra-01/referencia-*.png`. Fotos: `vistas-barra-01/fotos/`.

## O que mudou
**S1 · Vista Lateral.** `MillView.Side` (2D usa `ViewCamera.Side`, 3D usa `SceneView.Side`, os dois já existiam no Core). Botão `side` na coluna, depois de Frontal, ícone retângulo com faixa à direita. Fresa: lado (YZ) no 2D e no 3D. Torno: só no 3D (como as outras vistas), olhando a face pelo eixo.

**S2 · 2D | 3D no gráfico.** A faixa `GraphHeader` some. O seletor vira o primeiro item da coluna da direita, em cima do Cotas: HTML no 3D (`scene3d.js`) e Avalonia no 2D (`BuildFloatTools2D`). No PC aparece também "2D + 3D" (como antes, só com largura). O cartão do painel de posição ficou com largura máxima `100% - 104px` para não cobrir o seletor no celular (o texto longo da fresa termina em "…").

**S3 · Barra suspensa.** `SimFooter` saiu do rodapé e virou barra suspensa dentro da coluna do 2D (novo `MainView.SimBar.cs`); no 3D sozinho a barra é HTML (`ensureSimBar` reescrito no `scene3d.js`). As duas têm: alça, |◀ ◀ ▶ ▶ ▶|, Visual (só o olho), velocidade, ▾ recolher, linha do tempo com as marcas das trocas e "passo/total", status de uma linha (posição, T, G, tempo, "sem problemas" ou ⚠ N) com ⌄ para o status completo. Tocar no ⚠ do 3D abre a mesma lista do botão G00. Visual, velocidade e ⚠ da barra do 3D abrem os menus do app (o 3D some enquanto o menu está aberto, como já era).
- Arrastar a alça: ao soltar gruda em cima ou embaixo (a mais perto); toque simples troca. Borda e recolhida ficam em `localStorage` (`cc.simbar.edge`, `cc.simbar.min`) e a barra do 2D e a do 3D andam juntas.
- Em cima, a barra não cobre a coluna de botões e fica abaixo do painel de posição; no PC (área larga) encosta à direita, ao lado do painel.
- Barra larga (≥ 600 px, PC e deitado): linha do tempo na mesma linha dos botões. Em cima e estreita: Visual e velocidade saem para caber.
- Saíram: chip "Ciclo" do 2D (o tempo está no status; "Estatísticas ›" ficou no status completo) e o toque no vazio do 2D que escondia as informações.

**S4 · Conferência.** Fotos em 412×915, 915×412 e 1280×720 (lista abaixo).

Um commit só para S1–S3: as três fatias mexem nos mesmos arquivos (`MainView.GraphTools.cs`, `scene3d.js`) e foram conferidas juntas no navegador.

## Conferido (web local, Chromium sem tela, sem conta)
- T1 (Peças de teste) e REBAIXO_CANAL: 3D com barra embaixo, vista Lateral (face), barra arrastada para cima, 2D com a barra em cima, recolhida, Visual aberto pela barra do 3D, troca de borda no 3D refletida no 2D.
- F1: vista Lateral no 3D e no 2D.
- Deitado 915×412 e PC 1280×720 (3D, 2D, 2D + 3D).
- Suíte do Core: 2705 aprovados, 2 pulados (já eram), teste mestre incluído. Depois dos últimos ajustes: classes `Web*` e `CamJobGolden*` de novo, 111 aprovados.

## Não deu para conferir
- Celular de verdade (toque real no arraste da alça; Playwright usa o mouse).
- Play rodando: sem conta a simulação não anda; conferido com o passo final (`cc.step = fim`).
- Painel de posição aberto e arrastado para outro canto: a barra em cima usa a altura padrão do painel (recolhido 60 px, aberto 200 px) e não segue o cartão se ele for arrastado.

## Testes alterados
Nenhum.

## Decisões pendentes
Nenhuma. Decisão técnica da ficha mantida: só bordas de cima e de baixo.
