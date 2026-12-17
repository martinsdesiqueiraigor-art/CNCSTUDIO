# Volta SIM-FLUIDO-01: simulação fluida, saltos instantâneos e barra por tempo de máquina

Ficha: `docs/tarefas/SIM-FLUIDO-01.md` (OK do Igor em 17/12). Referência aprovada em 17/12: project files `sim-fluido-01/referencia-sim-fluido.png`. Fotos: `sim-fluido-01/fotos/`.

## O que mudou
**S0 · Medida.** `MainView.SimDiag.cs`: com `localStorage cc.simdiag = 1`, cada ida do 3D até o alvo vira uma linha no console e em `window.ccSimDiag` (quadros, tempo de relógio, simular, malha, enviar, MB). Desligado por padrão, nada na tela.

**S1 · Um laço só.** `MainView.SimLoop.cs`: os três `DispatcherTimer` (`_simTimer`, `_animTimer`, `_frame3D`) saíram. Um laço com `TopLevel.RequestAnimationFrame` avança o relógio, atualiza o 2D, simula o 3D e envia o que mudou. Parado e em dia, não roda.

**S2 · Play pelo tempo de máquina.** Core `Trajectory/MoveTiming.cs`: início e duração de cada movimento pela regra do tempo estimado (rápido pela velocidade de rápido, corte pelo avanço, G04 conta; corte sem F usa 1000 mm/min só para aparecer). O play anda `quadro × velocidade`; os passos que terminam entram de uma vez, parando no primeiro alarme. Velocidade 1×, 2×, 5×, 10× (padrão), 20×, 50×, 100× (`cc.speedx`; o `cc.speed` antigo fica sem uso).

**S3 · Saltos sem animar.** Fim, início, passos, marcas e soltar a barra: o 3D simula sem desenhar (30 ms por quadro) e troca a imagem uma vez ao chegar; "3D nn%" no status se passar de 0,3 s. Core: pontos de retorno também servem para saltar para a frente; o fim do programa é um ponto; o número de pontos cresce até 128 se couber em 24 MB (antes 16, ou 12 no voxel; continua o mínimo). `HeightMap.Restore` marca só os blocos com célula diferente (antes refazia a malha inteira).

**S4 · Barra por tempo e balão.** As duas barras (2D Avalonia e 3D HTML) andam em tempo de máquina, com "03:12 / 12:29" e as marcas das trocas no instante delas. Arrastando: balão acima da barra com linha, T, tempo e o código da linha; 2D e ferramenta seguem o dedo; o material segue com teto (fresa 150 ms, torno 300 ms) e completa ao soltar (salto). Comando novo `seekend` na barra do 3D; `seek` agora leva ms.

**S5 · Malha mais barata.** No play o material é refeito no máximo a cada 66 ms (fresa) ou 100 ms (torno); a ferramenta anda a cada quadro. `Scene3DView.Sync` sem a cópia `ToArray` (o JS já copia com `slice`).

Commits: S0 sozinho; o Core de S2 e S3 num commit; S1 a S5 da web num commit (mexem nas mesmas funções: `Frame3D`, `SetStep`, play e barra, e foram conferidos juntos no navegador).

## Medida no navegador (Chromium sem tela no PC da nuvem, celular 412×915)
| | Antes | Depois |
|---|---|---|
| F1 "ir ao fim" | 1.417 ms, 14 quadros, 36 MB | 171 ms, 1 quadro, 9 MB |
| T1 "ir ao fim" | 2.078 ms, 14 quadros, 57 MB | 296 ms, 1 quadro, 11 MB |
| F1 "ir ao início" | 195 ms | 74 ms |
| F1 arrastar para trás 30 posições (dedo de 1 s) | 6,2 s, 85-140 ms travado a cada posição | 2,2 s, material a cada 150 ms |
| T1 arrastar para trás 30 posições | 5,5 s | 3,5 s |
| Play | 5 passos/s (F1 levaria 21 min) | 10× o tempo real (F1 em ~75 s) |

Celular de verdade é mais lento que o PC da nuvem (talvez 3 a 5 vezes); a proporção deve ser parecida.

## Conferido
- Suíte do Core: 2.760 aprovados, 2 pulados (já eram), teste mestre incluído. 8 testes novos em `SimFluido01Tests` (tempo total = tempo estimado em F1 e T1; movimento longo dura mais; G04; relógio nunca volta; segunda ida ao fim só copia; saltar dá o mesmo material que cortar; volta marca só os blocos mudados).
- Navegador (build local de teste com a conta liberada só nessa cópia, nada disso foi para o ramo): F1 e T1 no 3D (fim, início, play 10×, arrastar e soltar), F1 no 2D com balão, PC 1280×720 em Simular com balão.

## Não deu para conferir
- Celular de verdade (toque real no arrasto; Playwright usa o mouse).
- Com conta real: o play e os botões |◀ ▶| pedem conta; conferi numa cópia local com a checagem desligada.
- Alarme parando o play no meio (lógica igual à de antes, sem programa de teste com erro no navegador).

## Achados (fichas próprias, se o Igor quiser)
- Torno: a malha da peça tem 233 mil vértices (7,9 MB) e as arestas são calculadas de novo a cada malha (`FeatureEdges`, 30-60 ms no PC). É o que ainda pesa no arrasto do torno. Arestas explícitas no `LatheSolidRenderer` ou menos divisões cortariam isso.
- Durante o arrasto o painel de posição e o status mostram o passo de antes; atualizam ao soltar. O balão já mostra a linha do dedo.
- Pausar no meio de um movimento longo volta ao fim do último passo inteiro (como antes).

## Testes alterados
Nenhum.

## Decisões pendentes
Nenhuma.
