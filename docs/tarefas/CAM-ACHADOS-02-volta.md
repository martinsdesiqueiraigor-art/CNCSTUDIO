# CAM-ACHADOS-02 — Volta (achados pequenos da peça-teste F1)

Ficha M aprovada pelo Igor (29/11, 01:53); plano aprovado (03:01). Base `371e921`. Dois commits: `9cd7c76` (a, Core) e `15e97d3` (b, tela). Nenhum G-code mudou; formato do `.casillas-job` igual.

## Fatia a: Core
- **Achado 3, rebaixo com forma dentro:** `HoleRecognizer` deixa de fora o furo que tem outra face dentro do círculo subindo acima do fundo ("Rebaixo com forma dentro: fica para bolsão ou 3D."). Na F1, o Ø40 da calota sai da lista; Ø20, 4 × Ø9 e 2 × Ø6,8 continuam.
- **Achado 4, topo do 3D:** desbaste e acabamento 3D comparam com o ponto mais alto do modelo com folga de 0,001 mm (`ModelZ.TopTolerance`).
- **Achado 7, peça ao lado do trabalho:** `CamJobPart.VerifyFile(job, exists, pastaDoTrabalho)`: se o caminho guardado sumiu, usa o arquivo de mesmo nome na pasta do trabalho e devolve o caminho novo. `CamJobPart.IsStl` e `StlUnitNote`.
- **Achado 9, gouge desprezível:** `CamStockCompareResult.GougeDepth` e `SmallGouge` (menos de 1 mm³ ou menos de 0,05 mm); veredito novo `CamStockVerdict.SmallGouge` no resumo. `HasGouge` não mudou. **Medido no .exe (29/11, 03:03, F1 com a malha do STEP):** 1 região de gouge em X15–16 Y30 (parede do bolsão aberto) depois do acabamento 3D, "0,0 cm³" (poucas células, bem abaixo de 1 mm³): fica Conferir.
- **Achado 8, F1 em STL:** `F1Part` aponta `F1.stl`; `F1.casillas-job` e `F1-lateral.casillas-job` regravados (só o caminho da peça). `F1.nc` e `F1-lateral.nc` idênticos.
- Testes: `CamAchados02Tests` (7 casos: furação da F1, topo 3D com ruído, peça ao lado, 4 casos de gouge pequeno/grande). **Alterado (autorizado na ficha):** `PecasTeste/F1Part.cs` (peça `F1.stl`). Core **2311 verdes**; 8 G-codes intactos.

## Fatia b: tela
- "Peça" do Trabalho aceita STEP ou STL (filtro "Modelo 3D (STEP, STL)"); STL lido pelo Core; console: "STL da peça lido em …" (Info) e "Peça em STL lida em mm…" (Conferir).
- Abrir trabalho (faixa, tela inicial e recentes) e Salvar guardam o caminho do arquivo (`JobView.JobPath`); peça achada ao lado → Info "Peça achada ao lado do trabalho: … Salve o trabalho para guardar o caminho novo."
- Gouge pequeno: linha **Conferir** no console ("Gouge pequeno na operação …: … mm³ …") e selo amarelo "gouge pequeno" na árvore; gouge grande continua Erro e vermelho.
- **Achado 10:** escolher outro perfil ("Usar este perfil", Preparação) ou salvar um perfil refaz o Trabalho aberto na hora (`JobView.MachineChanged`).
- `docs/testes/F1-roteiro.md`: peça em STL achada sozinha, Código NC igual ao `F1.nc` inteiro, gouge pequeno como Conferir, perfil sem reabrir.
- App compila sem avisos. Tela não vista aqui (STEP e 3D não abrem no ambiente do Claude).

## Teste no .exe (Claude, PR 237, 29/11, 03:17–03:23)
- **F1:** aberto dos recentes (o arquivo guarda só `F1.stl`): peça achada ao lado e 3D aberto sozinho. Com o banco F1: 13 operações prontas, **Código NC idêntico ao `F1.nc` inteiro** (8917 linhas); console **sem nenhum gouge** (com STL, a malha é a do teste).
- Furação reconhecida: Ø20, 4 × Ø9 e 2 × Ø6,8 (os dois últimos "já tem operação"); "1 × Ø40: Rebaixo com forma dentro: fica para bolsão ou 3D." em Não reconhecidos.
- **F1-lateral:** perfil "F1: 4o eixo B na mesa" criado e "Usar este perfil" com o trabalho aberto: árvore e código atualizados na hora (2 operações prontas), sem reabrir. Código igual ao `F1-lateral.nc`.
- **Achado novo (12, fora desta ficha):** trocar o banco ativo com o trabalho aberto não refaz o bruto por operação: o resto ficou "forma da T1 desconhecida" (do banco anterior) até desligar e ligar "Bruto por operação". Já acontecia antes (no #236 passou despercebido porque a peça foi relocalizada depois).
- Não visto: a linha Info "Peça achada ao lado do trabalho" (a troca de banco reescreveu o console logo depois) e o Conferir do STL, que só aparece ao escolher a peça (ao abrir o trabalho não sai).

## O que o Igor confere no .exe (`F1-roteiro`)
1. Copiar `F1.casillas-job` e `F1.stl` da pasta `Missoes Casillas\pecas-teste\F1` (já atualizados) e abrir: a peça é achada sozinha.
2. Código NC igual ao `F1.nc` inteiro; console sem Erro de gouge.
3. Furação reconhecida sem o Ø40 (aparece em "de fora"); trocar o perfil com o `F1-lateral` aberto atualiza na hora.

## Limites
- STL sem unidade: sempre mm (aviso Conferir).
- Peça ao lado: só pelo nome do arquivo; dois arquivos de mesmo nome em pastas diferentes não são distinguidos.
- Limiar do gouge pequeno medido numa peça só (F1); pode precisar de ajuste com outras peças.
