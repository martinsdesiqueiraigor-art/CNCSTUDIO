# 04 · Fundamentos matemáticos

Commit auditado: 0d5765b

Fórmulas lidas no código. Medidas em mm, ângulos em graus, salvo indicação. Relacionados: [catálogo](02-catalogo-estrategias.md) · [motor geométrico](03-motor-geometrico.md). Remoção de material: [estoque evolutivo](05-estoque-evolutivo.md).

## 1. Passes em Z
`CamLevels.Depths`, `src/CncStudio.Core/Cam/ToolPath.cs`.

`n = ⌈(Ztopo − Zfundo) / ap⌉` e `Zi = Ztopo − (Ztopo − Zfundo) · i / n`

`ap` = passe em Z digitado. O passe real nunca passa de `ap`; o último é exatamente o fundo.

## 2. Deslocamento de contorno
`Contour.OffsetLeft`, `src/CncStudio.Core/Cam/Contour.cs:123`.

- Reta: `P' = P + d · N`, com `N` normal à esquerda.
- Arco: `R' = R ± d`, mesmo centro. Se `R' ≤ 0`, recusa.
- `d = r + sobremetal`, com `r` raio da ferramenta.
- Canto: `c = t0 × t1`. Se `c · d < 0`, abre vão e entra arco de raio `|d|` na quina. Senão, encontro dos trechos.
- Tangente quando `|c| < 1e-9`.

Um vão de ângulo `α` (rad) gera arco de comprimento `|d| · α`. Com `d = 5` e `α = 1e-4`, dá 0,0005 mm: passa do limite de 1e-7 do código e some no arredondamento de 0,001 do pós. É o achado A1.

Área com sinal: fórmula de Green por trecho (`Segment2.AreaTerm`, `src/CncStudio.Core/Cam/Geometry2D.cs`).

## 3. Rampa e hélice
- **Rampa do contorno** (`src/CncStudio.Core/Cam/Operations.cs:412,420`): `L = Δz / tan(θ)`. `L` = caminho na descida; `θ` = ângulo digitado.
- **Rampa padrão do bolsão**: uma volta. Avisa quando `Δz > 0,176 · perímetro`, ou seja, acima de 10°.
- **Hélice** (`src/CncStudio.Core/Cam/PocketOptions.cs:336,363`): `rp = (Dh − D) / 2` e `voltas = ⌈Δz / p⌉`. `Dh` = Ø do furo, `D` = Ø da fresa, `p` = descida por volta. Cada volta sai em dois meios arcos.
- **Limite de avanço em Z** (`src/CncStudio.Core/Cam3D/LoopPath.cs`, voltas 3D): `F = min(Fxy, Fz · L / Δz)`.

No contorno e no bolsão em rampa, o avanço é `FeedXY` inteiro (`src/CncStudio.Core/Cam/Operations.cs:432,438`; `src/CncStudio.Core/Cam/PocketOptions.cs:369`), sem esse limite. O cálculo é diferente entre 2D e 3D.

## 4. Chanfro em V
`ChamferOffset`, `src/CncStudio.Core/Cam/Operations.cs:207-248`.

`d = P · tan(α/2) − W`

`P` = profundidade da ponta; `α` = ângulo incluído; `W` = largura do chanfro; `d` = distância do eixo à aresta. Considera ponta afiada.

## 5. Ponta da broca
`DrillSpec.TipLength`, `src/CncStudio.Core/Cam/CamJob.cs:37`; no torno, `src/CncStudio.Core/Cam/LatheFromGeometry.cs:59-63`.

`h = (D/2) / tan(β/2)` e, no furo passante, `Zfinal = Zfundo − h − saída`

`β` = ângulo da ponta. Sem o ângulo, a operação fica incompleta.

## 6. Adaptativo: largura de corte
`AdaptiveLevel.TryStep` e `Pick`, `src/CncStudio.Core/Cam/Adaptive.cs:497-561`.

- Passo: `s = min(max(carga, 3c), max(r/2, c))`, com `c` = célula da grade.
- Direções: `θk = θ0 + k · 2°`, `k` de −65 a 65.
- Largura estimada: `ae = N · c² / s`. `N` = células novas que o passo limparia.
- Alvo: `0,85 · carga`. Descarta `ae > alvo`; prefere a da direita que chega perto do alvo.
- Raio mínimo: `Δθmáx = 2 · asin(s / (2 · Rmín))`.
- Célula: `c = max(min(0,02·D, 0,25), max(tamanho/1500, 0,01))` (`:664`).

O código controla a **largura média do passo**, não o ângulo de engajamento. Para referência, o ângulo seria `φ = acos(1 − ae/r)`; essa conta **não existe** no código. Também não há correção de avanço por cavaco fino.

## 7. Drop-cutter
Altura mais baixa em que a ferramenta encosta na malha sem entrar, em (x, y).

**Esférica** (`src/CncStudio.Core/Cam3D/DropCutter.cs:166-245`), altura do centro:
- Vértice V: `zc = Vz + √(r² − dx² − dy²)`, se `dx² + dy² ≤ r²`.
- Face de normal unitária n: `zc = (n·A + r − nx·x − ny·y) / nz`; o contato `(x − r·nx, y − r·ny)` precisa cair no triângulo.
- Aresta de direção u: resolve `(1 − uz²)·s² − 2·k·uz·s + (wx² + wy² − k² − r²) = 0`, com `k = wx·ux + wy·uy`, e `zc = P0z + s`.
- Ponta: `z = max(zc) − r`.

**Topo**: contato exato do disco (`FlatCutter`, `src/CncStudio.Core/Cam3D/SurfaceCutters.cs`). **Toroidal**: miolo plano mais 72 esferas no anel (`BullCutter`), portanto aproximada; `Cam3D01Tests.Toroidal_na_rampa_bate_com_a_conta` confere o caso da rampa.

**Entre amostras.** A altura é exata no ponto, mas a varredura liga pontos a 0,5 mm com retas, sem conferir o meio (`src/CncStudio.Core/Cam3D/SurfaceFinish.cs:132-144`). Junto de parede em pé, a altura muda aos saltos e a reta passa por dentro da peça.

Medição desta auditoria, fresa esférica Ø6, ressalto de 20 mm, tolerância 0,01:

| Posição da parede (X) | Invasão da esfera na peça (mm) |
|---|---|
| 20,00 | 0,128 |
| 20,13 | 0,332 |
| 20,25 | 0,218 |
| 20,37 | 0,332 |

## 8. Crista
`h = r − √(r² − ae²/4)` (`src/CncStudio.Core/Cam3D/SurfaceFinish.cs:292` e `src/CncStudio.App/Modules/JobView.Props.cs:421`).

`ae` = passo lateral. Vale em superfície **plana**. Em rampa a distância real entre passadas cresce, e o programa não calcula isso.

## 9. Resto 3D
`src/CncStudio.Core/Cam3D/SurfaceRest.cs`: sobra = altura simulada − altura da peça, célula a célula. A previsão por fresa usa a altura mínima da ponta de cada candidata. Detalhes do mapa: documento 05.

## 10. Quarto eixo
**Enrolamento** (`src/CncStudio.Core/Cam/RotaryWrap.cs:48-94`):

`A = ±(A0 + (v/R)·180/π)` e `F = Fs · √(du² + dA²) / √(du² + dv²)`

`v` = comprimento no arco (mm); `R` = raio; `dA` = giro em graus; `Fs` = avanço na superfície. A fórmula de F supõe que o comando trata grau como milímetro. No Siemens sai `FGROUP(X,Y,Z)`.

**Face girada** (`src/CncStudio.Core/Cam/RotaryIndexing.cs:69-71,92,150`):

`Δz = Zpivô + H` e `Zgiro = max(Zpivô + max(Rseg, H + 10), Zmáx + Δz)`

`H` = distância do eixo à face; `Rseg` = raio livre. `CamJobBuilder` nunca informa `Rseg` (`src/CncStudio.Core/Cam/CamJob.cs:648-649`), então vale 0. Uma barra quadrada de lado `2H` tem quina a `H·√2`. A folga de 10 mm só basta com `H < 24,1 mm`, a menos que o Z seguro cubra. É o achado A5.

## 11. Torno: compensação do raio da ponta
`src/CncStudio.Core/Cam/LatheNoseCompensation.cs:79-161`.

- Centro: perfil deslocado de `R` para fora do material.
- Ponta teórica: `P = C + (−R, −R)` no externo e `(−R, +R)` no interno, em (Z, raio).

Reta paralela ao eixo e face não mudam; cone e arco mudam. Conferido por `TornoTnr01Tests.Ponta_teorica_mantem_retas_paralelas_e_faces_e_muda_o_cone`.

## 12. Torno: alcance da pastilha
`src/CncStudio.Core/Cam/LatheReach.cs:49-67`: `γ = 180 − κ − ε − 2`, entre 0 e 90.

`κ` = ângulo do suporte; `ε` = ângulo da pastilha; 2° de folga. Pastilha redonda ou sem cadastro: não confere.

## 13. Rosca
`src/CncStudio.Core/Cam/Lathe.cs:583-586`:
- Altura: `h = 0,6134·P` (externa) ou `0,5413·P` (interna), se não digitada.
- 1º passe: `max(0,05; 0,35·h)`. Entrada: `2·P`. Saída: `1·P`.
- Profundidades: `MachineExecutor.ThreadDepths`; o teste `LatheTests.ProfundidadesDoG76CrescemComRaizQuadrada` confere a forma.
- Aviso quando `n · P > 3000 mm/min`.

São valores assumidos quando o campo fica zerado. A tela nasce com os campos vazios e marcados (`LatheJobInfo.NewBlank`, `src/CncStudio.Core/Cam/LatheJob.cs:1062`).

## 14. Rotação e avanço
- Rotação: `n = 1000·Vc / (π·D)`. Existe no Assist (`src/CncStudio.Core/Assist/AssistLibrary.cs:57,76`) e no simulador do torno (`src/CncStudio.Core/Execution/MachineExecutor.Lathe.cs:178`).
- **O CAM não calcula** rotação nem avanço da fresa: usa o que foi digitado ou copiado do banco. O torno escreve G96 com a Vc digitada.
- Macho: deveria ser `F = P · n`. Nada confere.

## Existentes, incompletos e ausentes

| Cálculo | Situação |
|---|---|
| Passes em Z, deslocamento, rampa, hélice, chanfro, ponta da broca | Existe |
| Drop-cutter esférico e de topo | Existe |
| Crista em plano, resto por altura | Existe |
| Enrolamento e avanço corrigido | Existe |
| Compensação de ponta e alcance no torno | Existe |
| Drop-cutter toroidal | Incompleto: anel por amostras |
| Conferência entre pontos | Incompleto: existe nas voltas e na passada, falta na varredura |
| Engajamento | Incompleto: largura média, sem ângulo |
| Raio de giro da peça | Incompleto: ignora a quina |
| Limite de avanço em Z na rampa | Incompleto: só no 3D |
| Crista em rampa | Ausente |
| Avanço por dente e cavaco fino no CAM | Ausente |
| Potência, força e deflexão no CAM | Não achado no CAM; ver o bloco Assist |
| Passo do macho | Ausente |
| Compensação de avanço em arco interno | Ausente |

## Questões pendentes
- O desvio máximo do anel de 72 esferas da toroidal não foi medido em todas as inclinações.
- O erro real da largura do adaptativo só foi visto pelo teste que passou, não remedido aqui.
