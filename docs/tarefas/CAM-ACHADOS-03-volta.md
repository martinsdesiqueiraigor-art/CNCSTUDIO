# CAM-ACHADOS-03 — Volta (banco refaz o bruto; avisos da peça ao abrir)

Ficha P aprovada pelo Igor (29/11, 03:30). Base `8488257`. Só tela (`src/CncStudio.App/Modules/JobView*.cs`); Core, G-code e arquivo iguais.

## O que mudou
- **Achado 12 da F1:** trocar o banco ativo na faixa refaz o trabalho logo depois do evento de seleção (`Dispatcher.UIThread.Post(() => Refresh(keep: true))`): bruto por operação, resto e programa com o banco novo. Antes o resto ficava "forma da T1 desconhecida" (banco anterior) até desligar e ligar "Bruto por operação".
- **Avisos da peça fixos no console** (2º commit): o canal de mensagens é limpo a cada refazer (`Refresh`), então os avisos sumiam segundos depois de abrir. Agora entram na lista fixa do console (`PartNotes`, junto dos avisos da geração): Info "Peça achada ao lado do trabalho: … Salve o trabalho para guardar o caminho novo." (enquanto o trabalho aberto aponta o arquivo achado) e Conferir "Peça em STL lida em mm…" (sempre que a peça é STL). A 1ª tentativa (somar ao texto de leitura da peça) foi trocada por esta: no .exe as linhas sumiam do mesmo jeito.
- `docs/testes/F1-roteiro.md`: passo A.2 sem o liga/desliga.

## Teste no .exe (Claude, PR 238, 1º commit, 29/11, 03:47–03:51)
- F1 aberta com o banco F1: 13 prontas. Trocar para "Ferramentas fresa": o resto acusa a forma desconhecida (esperado). **Voltar para "F1 aluminio": 13 prontas sozinhas, bruto 13 calculados, sem liga/desliga.** Achado 12 resolvido.
- Os avisos da peça não apareceram (o refazer limpa o canal): corrigido no 2º commit.

## Teste no .exe (Claude, PR 238, 2º commit, 29/11, 03:59–04:02)
- F1 aberta dos recentes: 13 prontas; console com Conferir "Peça em STL lida em mm…" e Info "Peça achada ao lado do trabalho: C:\Users\Usuario\Desktop\Missoes Casillas\pecas-teste\F1\F1.stl…". Nenhum gouge.
- Enviado ao Code e simulado até o fim: 8892 blocos, 8916 movimentos, T1–T6, ≈17 min 59 s, **0 erros**, 13 avisos; 3D no fim com o bolsão e a ilha Ø16, furo Ø20, bolsão aberto, canal, calota, 4 × Ø9 e 2 × Ø6,8.

## Testes
- App compila sem avisos. Core **2311 verdes** (nada mudou nele); 8 G-codes intactos. Nenhum teste novo nem alterado (só tela).
- Tela não vista aqui (3D e STEP não abrem no ambiente do Claude): conferir no .exe.

## O que o Igor confere no .exe (`F1-roteiro`)
1. Abrir a F1 com outro banco ativo; trocar para "F1 aluminio": 13 operações prontas sozinhas, resto sem erro.
2. Console ao abrir: Info "Peça achada ao lado do trabalho" e Conferir "Peça em STL lida em mm".
3. Código NC igual ao `F1.nc`.
