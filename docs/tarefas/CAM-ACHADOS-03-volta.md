# CAM-ACHADOS-03 — Volta (banco refaz o bruto; avisos da peça ao abrir)

Ficha P aprovada pelo Igor (29/11, 03:30). Base `8488257`. Só tela (`src/CncStudio.App/Modules/JobView*.cs`); Core, G-code e arquivo iguais.

## O que mudou
- **Achado 12 da F1:** trocar o banco ativo na faixa refaz o trabalho logo depois do evento de seleção (`Dispatcher.UIThread.Post(() => Refresh(keep: true))`): bruto por operação, resto e programa com o banco novo. Antes o resto ficava "forma da T1 desconhecida" (banco anterior) até desligar e ligar "Bruto por operação".
- **Avisos ao abrir:** a leitura da peça ao abrir o trabalho (`LoadPartMesh`) não apaga mais as linhas do abrir: o Info "Peça achada ao lado do trabalho" (CAM-ACHADOS-02) fica, e soma "STL/STEP da peça lido em …" e, se a peça é STL, o Conferir "Peça em STL lida em mm…".
- `docs/testes/F1-roteiro.md`: passo A.2 sem o liga/desliga.

## Testes
- App compila sem avisos. Core **2311 verdes** (nada mudou nele); 8 G-codes intactos. Nenhum teste novo nem alterado (só tela).
- Tela não vista aqui (3D e STEP não abrem no ambiente do Claude): conferir no .exe.

## O que o Igor confere no .exe (`F1-roteiro`)
1. Abrir a F1 com outro banco ativo; trocar para "F1 aluminio": 13 operações prontas sozinhas, resto sem erro.
2. Console ao abrir: Info "Peça achada ao lado do trabalho" e Conferir "Peça em STL lida em mm".
3. Código NC igual ao `F1.nc`.
