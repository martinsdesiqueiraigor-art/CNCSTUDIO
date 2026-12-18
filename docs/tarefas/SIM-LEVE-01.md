# Ficha SIM-LEVE-01: simulação mais leve no arrasto da barra (torno primeiro)
Tamanho: M (sobe para G se a causa da fresa exigir mudança na simulação) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 703f369 · Ramo: ajuste-SIM-LEVE-01 · Pasta: C:\Projetos\_worktrees\SIM-LEVE-01
Objetivo: no Code web (celular e PC), arrastar a barra e simular ficam leves no torno e nos programas de fresa que hoje travam, sem perda de qualidade visível na peça parada.
Ler: @src/CncStudio.Web/MainView.Sim3D.cs (`Frame3D`, `DragRefreshMs*`, `PlayRefreshMs*`) · @src/CncStudio.Core/Rendering/LatheSolidRenderer.cs (`EmitQuads`) · @src/CncStudio.Core/Scene/SceneMeshes.cs (`Turning`) · `SolidMesh.Edges`/`FeatureEdges` (src/CncStudio.Core/Rendering/SolidMesh.cs) · `Scene3DView.Sync` · `docs/tarefas/SIM-FLUIDO-01-volta.md` (números de antes e achados)
Pode mexer: @src/CncStudio.Web/ (exceto arquivos protegidos) · src/CncStudio.Core/Rendering (LatheSolidRenderer, SolidMesh) e src/CncStudio.Core/Scene (SceneMeshes, SimulationScene) só no necessário abaixo · testes novos em tests/CncStudio.Core.Tests
Não pode mexer: versão desktop (src/CncStudio.App) e o que ela vê: tudo o que muda no Core entra **desligado por padrão** e só o Code web liga; simulação do material (`TurningStock`, `TurningSimulator`, `MaterialSimulator`: o que é cortado não muda, só o desenho); G-code; account.js, manifest.webmanifest, service-worker.js, PlatformModules.cs
Testes autorizados a mudar: nenhum (`WebGrafico01Tests`, `SimulationSceneTests`, `CoresPorFerramentaTests`, `TornoBedameFace01Tests` usam a malha do torno e ficam intactos porque o padrão não muda). Se algum quebrar, parar e perguntar.
Fora desta ficha (decisão do Igor 18/12): medir ou separar o Code em pacote próprio.

## Diagnóstico (leitura do código no dev 703f369, 18/12)
Três das ideias iniciais já existem desde a SIM-FLUIDO-01 (PR 301); a ficha não as refaz:
- **Pontos de retorno a cada N movimentos:** já existem no torno e na fresa (16 a 128, até 24 MB). Na T1 (214 movimentos) há um ponto a cada 2 movimentos; voltar no torno já é barato.
- **Um redesenho por quadro:** já é assim. O C# roda num laço só (`RequestAnimationFrame`) e o `scene3d.js` só desenha quando algo mudou (`dirty`), uma vez por quadro.
- **Teto de malha no arrasto e no play:** já existe (torno 300 ms no arrasto, 100 ms no play; fresa 150/66 ms).

O que pesa de verdade no torno (medido na S0 da SIM-FLUIDO-01: 233 mil vértices, 7,9 MB, arestas 30-60 ms no PC):
1. **Perfil sem simplificar.** O `TurningStock` tem fatias de 0,05 mm (até 1.500). Fatias seguidas iguais já viram um cilindro só, mas cada fatia de um cone, raio ou chanfro difere da vizinha e vira um anel inteiro de 45 quadriláteros (meia seção, 60 divisões). Um raio R2 ou um cone de 30 mm geram centenas de anéis que a vista não distingue.
2. **Arestas recalculadas a cada malha.** `SolidMesh.Edges` cai no `FeatureEdges(30)` (procura de arestas pelos ângulos entre faces) em 233 mil vértices. O torno sabe onde estão as quinas do perfil; não precisa procurar.
3. **Fresa (relato do Igor, 18/12): a simulação também trava em alguns programas.** A F1 está leve depois do PR 301, então o peso está no tipo de programa e ainda não foi medido. Suspeitos, por ordem: programa longo com segmentos muito curtos (milhares de movimentos de décimos de mm, comum em CAM 3D) que enchem a simulação e as linhas do percurso; bruto grande com a grade fina (muitos blocos de malha a refazer); pontos de retorno espaçados demais em programa longo (voltar percorre um intervalo grande); 4º eixo/3+2 no voxel; arestas (`FeatureEdges`) nos blocos da fresa. A S0 decide qual.
   **Primeiro caso medido (18/12, nativo, sem navegador):** `cam3` do Igor (CAM web, bolsão em B90 e B180, só 82 linhas e 56 movimentos; cópia em project files `sim-leve-01/cam3-fresa-4eixo.nc`). Trava só quando o programa vem com o 4º eixo (giro da mesa), porque aí a fresa simula em **voxel** em vez do mapa de alturas:

   | cam3 | mapa de alturas (sem 4º eixo) | voxel celular (160) | voxel PC (320) |
   |---|---|---|---|
   | simular tudo | 0 ms | 182 ms | 2.153 ms |
   | 1 malha inteira | 15-65 ms | 54 ms | 443 ms |
   | voltar 1 passo + malha | 0,1-0,4 ms | 50 ms | 450 ms |
   | "ir ao fim" em quadros | 1-2 | 21 | 135 |

   No navegador (interpretado, celular) isso fica várias vezes maior: segundos por passo. Duas causas vistas no código: (a) `VoxelStock.Restore` chama `MarkAllDirty()`, então **toda volta de passo refaz a malha inteira** (o mesmo defeito que a SIM-FLUIDO-01 corrigiu no `HeightMap.Restore`); (b) o corte no voxel é caro por movimento (2 s para 56 movimentos na grade do PC), muito além do mapa de alturas. Medição: `sim-leve-01/medicao-simbench.cs` (com `ROT=1` simula com o giro da mesa).
4. **Malha inteira reenviada.** Cada malha nova do torno é criada e enviada inteira ao three.js (nova `BufferGeometry` e cópia `slice`). Com 1 e 2 resolvidos ela fica dezenas de vezes menor; trocar o envio por perfil + revolução no JS fica como achado, só se a S4 mostrar que ainda pesa.

## Fatias
**S0 · Medir antes.** Usar o diagnóstico que já existe (`localStorage cc.simdiag = 1` → `window.ccSimDiag`) e acrescentar só o que falta: vértices e ms das arestas por malha. Build local (Chromium sem tela), celular 412×915 e PC 1280×720, T1 e F1: arrastar a barra para trás e para frente (30 posições em 1 s, como na Volta da SIM-FLUIDO-01), "ir ao fim", play 10 s a 10×. Números na Volta (antes). Sem mudar comportamento. Se a causa principal for outra, parar e avisar antes da S1.
Fresa que trava: medir também os programas que o Igor mandar (pedir antes de começar; guardar em `tests/pecas-teste/sim-leve/` só se ele autorizar o programa no repositório público, senão só nos arquivos do projeto). Para cada um: movimentos, tamanho médio do movimento, grade do bruto (colunas × linhas, voxel ou não), pontos de retorno e intervalo, ms por quadro em simular / malha / arestas / linhas do percurso / envio, memória. A Volta da S0 aponta a causa de cada programa e qual fatia a resolve.

**S1 · Perfil simplificado (vale sempre na web).** Novo parâmetro de tolerância no `LatheSolidRenderer.EmitQuads` / `SceneMeshes.Turning` (padrão 0 = como hoje; o desktop não muda). Com tolerância, fatias seguidas cujo raio externo, interno e do canal seguem em reta dentro da tolerância viram um anel só (tronco de cone), mantendo a mesma cor de ferramenta e as quinas (mudança de inclinação acima do limite fica). A web usa 0,01 mm na definição normal e 0,005 mm na alta. Teste no Core: na T1 completa, vértices caem pelo menos 5×; a silhueta (raio em cada fatia) difere menos que a tolerância; sem tolerância, malha idêntica à de hoje.

**S2 · Arestas do torno sem procurar.** Com a tolerância da S1 ligada, o próprio `EmitQuads` informa as arestas (quinas do perfil e bordas da meia seção) por `UseExplicitEdges`/`AddEdge`, e o `FeatureEdges` não roda para a peça do torno. Teste no Core: as arestas explícitas caem nas quinas do perfil da T1 (degraus, início e fim de raio e chanfro) e não sobram arestas nos cones lisos.

**S3 · Malha leve durante o arrasto, completa ao soltar.** Só enquanto o dedo arrasta (e no play): torno com 24 divisões na volta (18 na meia seção, múltiplo de 6 para o sextavado) e tolerância 0,05 mm; ao soltar, o salto da SIM-FLUIDO-01 já refaz o material: ele passa a refazer com a qualidade normal. Com a malha leve, baixar o teto do torno no arrasto de 300 ms para o da fresa (150 ms) se a medida da S4 confirmar. Fresa: sem mudança de malha; só se a S0 mostrar que voltar entre pontos de retorno pesa na F1, subir o teto de memória dos pontos no PC (24 → 48 MB; celular fica 24).

**S3F · Fresa: corrigir o que a S0 achou.** Já certo para o voxel (4º eixo/3+2): `VoxelStock.Restore` marca só os blocos com voxel diferente (como o `HeightMap.Restore`); teste no Core: voltar 1 passo no `cam3` marca só os blocos tocados por ele. Depois medir o custo do corte por movimento no voxel (`VoxelSimulator`) e, se for o gargalo, propor a correção (grade do celular menor só durante o play/arrasto, ou corte por fatias) antes de fazer. Só o que a medida apontar, dentro das mesmas regras (desenho mais leve, nunca o material simulado diferente; desktop no padrão de hoje). Candidatos já vistos no código: pontos de retorno com teto de memória maior no PC (24 → 48 MB) e intervalo menor em programa longo; arestas explícitas nos blocos da fresa no lugar do `FeatureEdges`; linhas do percurso enviadas por trechos (não o programa inteiro a cada mudança); grade do bruto mais grossa só durante o arrasto. Se a causa pedir mudança maior (por exemplo, juntar segmentos curtos na simulação), parar e propor ficha própria.

**S4 · Medir depois e conferir.** S0 de novo e comparação na Volta (vértices, MB, ms por malha, tempo do arrasto de 30 posições, "ir ao fim"). Fotos da T1 parada em normal e em alta, antes e depois, lado a lado (1280×720 e 412×915), para mostrar que a peça parada não perdeu qualidade. F1 e T1 abrindo no Simular. Suíte do Core uma vez mais o teste mestre.

**S5 · (opcional, só com OK do Igor depois da S4) Qualidade e rastro.** Trocar a opção "Definição alta" das Configurações por "Qualidade: Rápida / Normal / Alta" (Rápida = malha leve sempre; Alta = a de hoje com HD) e, talvez, "Rastro recente" (mostrar só os últimos movimentos do percurso no play). **Muda a tela: precisa de imagem de referência aprovada antes do código.** Só entra se a S4 mostrar que o celular ainda pesa; senão vira ficha própria ou sai.

Pronto quando (o Igor no celular e no PC, prévia dev):
0. O `cam3` (bolsão em B90/B180) simula no celular sem travar no play e no arrasto, com a vista do 4º eixo ligada e desligada, no 2D e no 3D.
1. Na T1, arrastar a barra para frente e para trás: a peça acompanha o dedo sem travar, parecido com a F1.
2. Ao soltar, a peça aparece com a qualidade de sempre (cantos, raios e chanfros sem facetas novas).
3. "Ir ao fim" e o play da T1 e da F1 não ficam mais lentos que hoje.
4. O .exe não muda (nada do desktop foi tocado; o padrão do Core é o de hoje).

Decisões técnicas desta ficha: simplificação só do desenho, nunca do material simulado; tolerâncias 0,01 / 0,005 / 0,05 mm (normal / alta / arrasto); desktop fica como está; pontos de retorno e redesenho único não são refeitos (já existem).
**A definir (Igor):** se tiver, outro programa de fresa sem 4º eixo que trave; S5 entra ou não (só depois da S4, e com imagem de referência).

## Imagens de referência
S0 a S4 não mudam a tela: não precisam de imagem. S5 muda as Configurações (Qualidade) e talvez o 3D (rastro): imagem aprovada antes do código dela.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Fotos do celular em 412×915 (em pé) e 915×412 (deitado). Peças-teste T1 e F1 no fim.
- Volta em `docs/tarefas/SIM-LEVE-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir (celular de verdade, toque real no arrasto, play com conta), testes alterados, decisões pendentes.
