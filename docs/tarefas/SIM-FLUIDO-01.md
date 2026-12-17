# Ficha SIM-FLUIDO-01: simulação fluida, saltos instantâneos e barra por tempo de máquina
Tamanho: M · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em b978a9c · Ramo: ajuste-SIM-FLUIDO-01 · Pasta: C:\Projetos\_worktrees\SIM-FLUIDO-01
Objetivo: no Code web (celular e PC), a simulação acompanha a barra sem travar ao arrastar, avançar e voltar; "ir ao fim", "ir ao início" e soltar a barra saltam quase na hora para o resultado, sem animar a ferramenta; o play anda pelo tempo real do programa (um movimento de 0,5 mm não dura o mesmo que um de 200 mm). Junta a BARRA-TEMPO-01 (barra por tempo de máquina, mostrando a linha ao arrastar).
Ler: @src/CncStudio.Web/MainView.Sim3D.cs (`Frame3D`, `UpdateStepAnimation`, `Rebuild3D`) · @src/CncStudio.Web/MainView.axaml.cs (`SetStep`, `SimTick`, `TogglePlay`, `SimCommandAsync`, `UpdateSpeed`, `BuildSteps`) · @src/CncStudio.Web/MainView.SimBar.cs · @src/CncStudio.Web/wwwroot/scene3d.js (`ensureSimBar`, ~linha 500-680) · @src/CncStudio.Web/Scene3DView.cs (`Sync`) · @src/CncStudio.Core/Simulation/SimulationDriver.cs · @src/CncStudio.Core/Simulation/MaterialSimulator.cs, `TurningSimulator.cs`, `VoxelSimulator.cs` (checkpoints) · @src/CncStudio.Core/Scene/SimulationScene.cs (`Refresh`) · @src/CncStudio.Core/Statistics/ProgramStatistics.cs (regra de tempo)
Pode mexer: @src/CncStudio.Web/ (exceto arquivos protegidos) · src/CncStudio.Core/Simulation, src/CncStudio.Core/Trajectory e src/CncStudio.Core/Scene (só o necessário abaixo) · testes novos em tests/CncStudio.Core.Tests
Não pode mexer: versão desktop (src/CncStudio.App), G-code gerado, `ProgramStatistics` (só ler a regra), account.js, manifest.webmanifest, service-worker.js, PlatformModules.cs
Testes autorizados a mudar: nenhum. `StepAnimation` e `LineStep` ficam no Core como estão (`StepAnimationTests`, `LinhaSim01Tests`, `SimulationFactoryTests` intactos); se algum quebrar, parar e perguntar.

## Diagnóstico (medido em 17/12 na nuvem, .NET 10 nativo, sem navegador)
Medido com o Core real, peças-teste T1 e F1, grade do celular (200) e do PC (400). O navegador roda o mesmo código interpretado (o `CncStudio.Web.csproj` não liga AOT), então lá cada número fica várias vezes maior: a S0 mede no navegador.

| | T1 (torno) | F1 (fresa) |
|---|---|---|
| Movimentos / passos | 214 / 130 | 6.335 / 6.265 |
| Tamanho do passo (menor · mediana · maior) | 0 · 13 · 133 mm | 0 · 1 · 144 mm |
| Tempo de máquina | 2 min 40 s | 12 min 29 s |
| Play a 5/s (hoje) | 26 s | 21 min (mais que a máquina) |
| "Ir ao fim" como hoje: quadros até chegar | 2 a 5 | 9 a 10 |
| Malhas reenviadas ao 3D nesse salto | 11 a 18 MB | 25 a 69 MB |
| Tudo de uma vez: simular + 1 malha | 9-24 ms + 13-27 ms | 88-113 ms + 34-44 ms |
| Voltar 1 passo (simular + malha) | 13-18 ms (a malha é quase tudo) | 28-34 ms (simular ~2 ms) |

O que isso mostra:
1. **"Ir ao fim" parece play** porque o 2D salta na hora, mas o 3D corre atrás do alvo 12 ms por quadro e, a cada quadro, refaz a malha e põe a ferramenta no ponto em que a simulação está. A pessoa vê a ferramenta cortando até o fim. No torno, cada quadro reenvia a peça inteira (7,9 MB).
2. **O gargalo ao arrastar e voltar é a malha, não a simulação.** Já existem 16 checkpoints por programa (12 no voxel); voltar é barato. O caro é `SimulationScene.Refresh` + `Scene3DView.Sync` (cópia `ToArray` e envio ao JS) feitos a cada quadro.
3. **Velocidade em passos por segundo:** cada linha dura o mesmo (1/5 s a 5/s), seja 0,5 mm ou 144 mm; o `StepAnimation` só reparte o tempo dentro do passo. Na F1 o play leva mais que a máquina.
4. **Três relógios** (`_simTimer`, `_animTimer` 16 ms, `_frame3D` 16 ms) do `DispatcherTimer`, fora do ritmo da tela; num quadro pode rodar o 3D sem a animação, ou as duas coisas duas vezes.
5. Corrigido da análise de 16/12: a fresa já reenvia só os blocos que mudaram; quem reenvia tudo é o torno.

## Fatias
**S0 · Medir no navegador.** Diagnóstico desligado por padrão (`localStorage cc.simdiag = 1`) que escreve na linha "Tela:" das Configurações: ms por quadro de simular, `Refresh` e `Sync`, MB enviados, quadros até chegar. Medir na build local (Chromium sem tela, celular 412×915 e PC 1280×720), T1 e F1: play 10 s, "ir ao fim", "ir ao início", arrastar a barra para trás. Números na Volta (antes). Sem mudar comportamento. Se a medida mostrar outra causa principal, parar e avisar antes da S1.

**S1 · Um laço só por quadro.** Os três timers saem; entra um laço no ritmo da tela (`TopLevel.RequestAnimationFrame` do Avalonia 11; se não servir no navegador, o `requestAnimationFrame` do scene3d.js chamando o C#). Por quadro, nesta ordem: avança o relógio do play, atualiza o 2D, simula o 3D dentro do orçamento, um `Refresh`, um `Sync`. Parado e em dia, o laço não roda nada. O status, o editor (`ScrollToLine`) e o painel de posição só mudam quando a linha muda, não a cada quadro.

**S2 · Play pelo tempo de máquina.** Core: `MoveTiming` (Trajectory) com o tempo acumulado de cada movimento pela mesma regra do `ProgramStatistics` (rápido pela velocidade de rápido, corte pelo avanço, G04 conta, movimento sem avanço com um tempo mínimo) e `At(tempo)` → movimento e fração. O play avança `tempo de máquina += quadro × multiplicador`; o passo (linha/passe) sai do movimento atual, então ◀ ▶, alarmes na linha e LINHA-SIM-01 continuam iguais. Velocidade vira multiplicador do tempo real: 1×, 2×, 5×, 10×, 20×, 50×, 100× (padrão 10×; F1 em ~75 s, T1 em ~16 s). O `cc.speed` antigo (N/s) é ignorado e cai no padrão. Teste: soma dos tempos = `Statistics.TotalTime`; `At` crescente e inverso do acumulado.

**S3 · Saltos sem animar.** "Ir ao fim", "ir ao início", ◀ ▶, toque numa marca da barra e soltar a barra são **salto**: o 3D mantém a imagem atual, simula com orçamento maior (até ~30 ms por quadro) **sem** `Refresh`, sem `Sync` e sem mover a ferramenta; ao chegar, um `Refresh` e um `Sync` só. Se passar de 300 ms, a barra mostra "3D nn%" no status (já existe `Progress3D`). Core: checkpoint também no fim do programa e em cada troca de ferramenta (além dos 16 de hoje, com teto de memória: celular ≤ 16 MB, PC ≤ 48 MB); depois de abrir o programa, o laço da S1 adianta a simulação até o fim nos quadros parados, guardando os checkpoints, sem mostrar. Assim "ir ao fim" depois do primeiro preparo é só restaurar. Teste no Core: depois de ter passado pelo fim, `RunToMove(total)` a partir do início não percorre nenhum trecho; voltar para qualquer movimento percorre no máximo um intervalo entre checkpoints.

**S4 · Barra por tempo e arrastar com a linha.** Nas duas barras (Avalonia no 2D, HTML no 3D): a posição é tempo de máquina / tempo total; as marcas das trocas de ferramenta vão para o tempo delas; o "passo/total" vira "03:12 / 12:29" (o passo vai para o status completo). Ao arrastar: um balão acima do dedo com "Linha 245 · T3 · 03:12"; o 2D e a ferramenta (2D e 3D) seguem cada movimento do dedo; o material segue dentro do orçamento enquanto arrasta e fica completo ao soltar (salto da S3); o editor vai à linha só ao soltar. O comando `seek` passa a levar tempo (ms de máquina), não passo.

**S5 · Malha mais barata.** Torno: durante o play a peça é reenviada no máximo ~10 vezes por segundo e sempre no fim do salto (hoje a cada quadro com mudança). `Sync` sem a cópia dupla (`ToArray`) quando o interop aceitar o span. Fresa e voxel: sem mudança de regra (já mandam só os blocos mudados), só o mesmo teto por segundo no play.

**S6 · Conferência.** S0 de novo (depois) e comparação na Volta. Fotos da barra com tempo e do balão ao arrastar em 412×915, 915×412 e 1280×720, comparadas com as referências. T1 e F1 abrindo no Simular.

Pronto quando (o Igor no celular e no PC, prévia dev):
1. "Ir ao fim" mostra a peça pronta sem a ferramenta andando (na F1, depois de aberta, em menos de 1 s no celular).
2. "Ir ao início" e soltar a barra também saltam sem animar.
3. Arrastar a barra para frente e para trás: a ferramenta e o 2D seguem o dedo sem travar; o balão mostra a linha e o tempo.
4. O play anda pelo tempo da máquina: G00 longo passa rápido, cortes curtos não "param" a simulação; 10× leva a F1 em pouco mais de 1 minuto.
5. A barra mostra "tempo / total" e as marcas das ferramentas no tempo certo.

Decisões técnicas desta ficha: tempo pela regra do `ProgramStatistics` (o mesmo "Tempo" que a barra já mostra); multiplicadores fixos com padrão 10×; o material completo só ao soltar a barra.
**A definir (Igor):** aprovar as imagens de referência abaixo antes da S2 e da S4.

## Imagens de referência (aprovar antes do código das fatias S2 e S4)
1. Celular em pé 412×915, Simular 3D, barra embaixo: "03:12 / 12:29" no lugar do passo e velocidade "10×".
2. A mesma barra com o dedo arrastando: balão "Linha 245 · T3 · 03:12" acima do polegar.
3. Status durante um salto demorado: "3D 45%" na linha de status da barra.
4. PC 1280×720 com a barra larga (tempo e velocidade na mesma linha).
S0, S1, S3 e S5 não mudam a tela e podem andar antes das imagens.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Fotos do celular em 412×915 (em pé) e 915×412 (deitado), comparadas com as referências.
- Volta em `docs/tarefas/SIM-FLUIDO-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir (celular de verdade, toque real no arraste, play com conta), testes alterados, decisões pendentes.
