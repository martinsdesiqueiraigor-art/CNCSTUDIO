# Ficha VOXEL-LEVE-01: corte do voxel (fresa com 4º eixo / 3+2) leve sem perder qualidade
Tamanho: G (muda a simulação do material no Core, usada pelo Code e pelo desktop) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 2df318e · Ramo: ajuste-VOXEL-LEVE-01 · Pasta: C:\Projetos\_worktrees\VOXEL-LEVE-01
Objetivo: o `cam3` do Igor (e qualquer programa com giro da mesa) simula, toca e arrasta no celular sem travar, com o mesmo material de hoje ou melhor.
Ler: @src/CncStudio.Core/Simulation/VoxelStock.cs (`Carve`) · @src/CncStudio.Core/Simulation/VoxelSimulator.cs (`CutPiece`, `CutLength`) · @src/CncStudio.Core/Simulation/SimulationFactory.cs (`VoxelLimits`) · `docs/tarefas/SIM-LEVE-01-volta.md`
Pode mexer: src/CncStudio.Core/Simulation (VoxelStock, VoxelSimulator, SimulationFactory só nos limites da grade) · testes novos em tests/CncStudio.Core.Tests · src/CncStudio.Web só se a S4 for aprovada
Não pode mexer: mapa de alturas (fresa 3 eixos) e torno; G-code; CAM; src/CncStudio.App (usa o mesmo Core: o desktop fica mais rápido junto, sem mudança de tela); arquivos protegidos
Testes autorizados a mudar: nenhum. `VoxelTests` (13), `CamVoxel01Tests` (4), `CamStockTimelineTests` (15), `SetupAxisTests` (12), `CoresPorFerramentaTests` e `WebGrafico01Tests` usam o voxel: se algum contar voxels e mudar por poucas unidades na borda do corte, **parar e perguntar** com o número antes/depois.

## Diagnóstico (medido 18/12, nativo, dev depois do PR 307)
O PR 307 já tirou o peso de **voltar** (voltar 1 passo: 450 → 62 ms no PC, 50 → 2 ms no celular). O que ainda pesa é **cortar para a frente** (play, ir ao fim, arrastar para a frente):

| cam3 (56 movimentos, B90/B180) | celular (grade 160) | PC (grade 320) |
|---|---|---|
| grade / tamanho do voxel | 160×40×160 · 0,31 mm | 320×79×320 · 0,15 mm |
| simular do início ao fim | 224 ms | 1.840 ms |
| carimbos da ferramenta | 5.308 | 9.600 |
| voxels examinados | 146 milhões | **2.001 milhões** |
| voxels removidos de fato | 0,35 milhão | 2,76 milhões |

No navegador (sem AOT, celular) isso fica várias vezes maior: segundos.

**Causa:** o corte carimba a ferramenta inteira (cilindro de 25 mm, `CutLength`) a cada **meio voxel** de caminho. Cada carimbo examina a caixa toda do cilindro (208 mil voxels no PC) para mudar só uma fatia fina na frente da ferramenta; o resto já foi tirado pelo carimbo anterior. São **725 voxels examinados para cada voxel removido**. Com a mesa em B90 a ferramenta fica deitada e a caixa cresce. Não é o programa (só 56 movimentos) nem a malha (já resolvida no PR 307).

## Fatias
**S0 · Medir antes.** Contadores só na medição (carimbos, voxels examinados, removidos, ms) para o `cam3` (cópia em project files `sim-leve-01/cam3-fresa-4eixo.nc`; não vai ao repositório sem OK do Igor; no teste, um programa sintético parecido: bolsão em B90 e B180) e para as peças de teste com giro (`F1-lateral`, `F1-unico`). Celular e PC. Guardar o material final de hoje (bits) para a S1 comparar. Se o navegador já receber o giro da mesa pelo cabeçalho (outra conversa), medir também no Chromium sem tela.

**S1 · Varrer o trecho de uma vez (o grosso do ganho).** Em vez de N carimbos por trecho reto, um corte só com o volume varrido: cada voxel da caixa do trecho é testado uma vez ("existe s no trecho em que o voxel está dentro da ferramenta"). Com a ferramenta numa direção fixa (3+2: o giro não muda durante o corte) é a interseção de intervalos de s:
- ao longo do eixo: 0 ≤ t(s) ≤ comprimento (linear em s);
- no raio: distância ao eixo ≤ raio (quadrática em s);
- ponta redonda ou toroidal: com o trecho perpendicular ao eixo (o bolsão de lado), a altura do perfil vale no ponto de menor distância e o teste continua exato; trecho inclinado com ponta não plana fica com os carimbos de hoje.
Trecho com o giro mudando (4º eixo contínuo) continua com carimbos. Arcos já viram polilinha: cada corda é um trecho reto.
Andar por pedaços (play e salto) dá o mesmo material: o varrido de [a, m] somado ao de [m, b] é o varrido de [a, b], voxel a voxel.
Teste no Core: trechos retos com fresa de topo, toroidal e esférica dão o mesmo material do carimbo fino (carimbo a cada 1/8 de voxel como referência), com diferença só em voxels de borda (até 0,5% dos removidos); cortar em 1, 2 ou 7 pedaços dá bits idênticos; o programa sintético examina menos de 1/10 dos voxels de hoje.

**S2 · Pular o vazio.** Nos carimbos que ficam (giro contínuo, trecho inclinado com ponta redonda): pular 64 voxels de uma vez quando a palavra já está vazia, e pular blocos 16³ sem material (contador de voxels cheios por bloco, atualizado no corte e no `Restore`). Teste: mesmo material, menos voxels examinados.

**S3 · Medir depois e conferir.** S0 de novo; tabela antes/depois na Volta. F1-lateral, F1-unico e cam3: material final igual ao guardado na S0 (diferença só na borda, contada). Suíte do Core uma vez mais o teste mestre. Fotos do cam3 no 3D antes/depois, se o navegador já receber o giro.

**S4 · (só com OK do Igor depois da S3) Qualidade.** Se a S3 ganhar 10× ou mais, proponho gastar parte do ganho em qualidade: celular com a grade "alta" de hoje (240 por lado, 6 milhões de voxels) como padrão, e PC com 400 por lado. Voxel menor = paredes e fundos do bolsão mais lisos. Não muda a tela (a opção "Definição alta" já existe). O Igor decide pela foto e pelo tempo medido.

Pronto quando (o Igor no celular, prévia dev):
1. O `cam3` com a vista do 4º eixo: play, "ir ao fim" e arrastar a barra para frente e para trás sem travar.
2. A peça cortada fica igual à de hoje (ou melhor, se a S4 entrar).
3. Fresa sem giro e torno: sem mudança.

Decisões técnicas desta ficha: varrido exato só onde a conta é exata (direção fixa; ponta plana, ou trecho perpendicular ao eixo); o resto continua com carimbos, mais rápidos pela S2. Nada de grade mais grossa no play (a qualidade não cai para ganhar tempo).
**A definir (Igor):** aprovar a ficha; depois da S3, se a S4 entra.

## Imagens de referência
S0 a S3 não mudam a tela. S4 também não (só a grade padrão); vai com fotos antes/depois para o Igor decidir.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez. Fatia G vai em PR próprio.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) no fim.
- Volta em `docs/tarefas/VOXEL-LEVE-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir (celular de verdade, cam3 no navegador se o giro ainda não chegar pelo cabeçalho), testes alterados, decisões pendentes.
