## CAM-DESEMPENHO-01: relatório
**Feito:**
- Fatia 1: o percurso de cada operação 3D fica guardado; só a operação que mudou, e as que dependem dela, são refeitas. O "Usinar resto" só é reaproveitado com malha, parâmetros e material exatamente iguais, sem tolerância.
- Fatia 2: a altura da fresa (drop-cutter) só testa o triângulo que ainda pode tocar: descarte por altura, do mais alto para o mais baixo, e pela distância da caixa do triângulo. Sem `HashSet` e sem alocar por triângulo. As faces escolhidas são definidas uma vez por operação, e o contato só é testado em quem alcança a altura final.
- Fatia 3: linhas do desbaste, do acabamento e da passada na superfície divididas entre os núcleos. Na web, em ordem.
- O G-code não mudou em nenhum caso comparado.

**Antes e depois na tela** (molde Ø100 × 40, 3 esféricas, STEP; Xeon E5-2680 v4; total / maior trava, em segundos):

| Ação | Antes | Depois | "Usinar resto" antes | "Usinar resto" depois |
|---|---|---|---|---|
| Abrir até tudo pronto | 9,5 / 3,4 | 5,7 / 0,9 | 48,4 / 4,4 | 19,6 / 0,6 |
| Mudar o avanço do acabamento | 5,0 / 1,8 | 2,3 / 0,5 | 35,7 / 1,4 | 3,2 / 0,3 |
| Mudar o passe em Z do desbaste Ø12 | 3,9 / 1,6 | 1,0 / 0,2 | 34,4 / 1,3 | 2,1 / 0,4 |
| Apagar operação | 4,0 / 1,9 | 1,1 / 0,5 | 32,1 / 0,3 | 1,9 / 0,2 |
| Desfazer | 7,6 / 3,2 | 2,6 / 0,7 | 35,8 / 1,4 | 3,3 / 0,3 |

De 1 a 3 repetições por caso; os tempos só valem para este PC. "Apagar" e "Desfazer" são da cópia do acabamento sem resto, e do próprio acabamento com resto.

**Trajetórias das 3 operações** (só o cálculo): STEP 1,43 s para cerca de 0,1 s; STL de 64 mil triângulos 9,5 s para cerca de 0,2 s. O STL de 478 mil triângulos abre em 16 s, com trava de 7 s. Antes, as 6 repetições do cálculo dele não acabaram em 14 min.

**Decisões:**
- No lugar da marca por triângulo e por núcleo, cada triângulo é testado só na primeira célula dele na busca. Dá o mesmo resultado sem guardar memória por núcleo.
- Normais não foram guardadas: sobram poucos testes, e elas ocupariam memória em malha grande. O ganho delas não foi medido.
- Fora do lote: tolerância ou recálculo parcial por células no resto, BVH, malha mais fina, B-Rep e voxels.

**Arquivos:**
- Core: `Surface3DMemory`, `CutterGrid`, `Cores` (novos); `Surface3D`, `DropCutter`, `SurfaceCutters`, `SurfaceFinish`, `SurfaceFollowPass`, `SurfaceRest`, `SurfaceRoughing`.
- Testes: `CamDesempenho01Tests`, `CamDesempenho01CutterTests`, `Referencia/OldCutters` (a conta antiga, só para comparar).

**Testes:**
- Aprovados: suíte completa do Core, 3.502. Os novos comparam a altura e o contato com a conta antiga bit a bit, na F2 e numa malha torta, em vários raios.
- G-code antes e depois (sha256): molde em STEP (com e sem "Usinar resto") e em STL de 7,6 e 64 mil triângulos (sem); esférica, toroidal e topo, com e sem passada na superfície; F1 e F2. Todos iguais. No resto de antes, 1, 2, 7 e 28 processadores também dão o mesmo.
- Reprovados: nenhum
- Não executados: 2 testes que a suíte já pula; `CncStudio.App.Tests` e o CAM na web.
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum

**Limitações e pendências:**
- O primeiro cálculo com "Usinar resto" ainda leva de 16 a 20 s. O que sobra não é a altura da fresa.
- A simulação do bruto não mudou: cerca de 1 s por operação, em um núcleo. É o que mais pesa agora depois de cada mudança.
- A memória com a peça aberta quase não mudou (pico de 1,4 GB; era 1,3 GB). Com o STL de 478 mil, o pico foi 2,3 GB.
- O G-code do STL de 478 mil não foi comparado: não havia um guardado de antes.
- Medido em janela de teste com a tela real da fresa, não no programa completo.

**Como validar:** abrir o `.exe` deste ramo e o da versão 733 com o mesmo trabalho 3D.
1. Abrir um trabalho com desbaste e acabamento 3D e esperar o bruto por operação.
2. Mudar o avanço do acabamento: a tela trava menos de 1 s.
3. Com "Usinar resto", apagar o acabamento e desfazer: volta em segundos, não em meio minuto.
4. Exportar o G-code nos dois e comparar: iguais.
