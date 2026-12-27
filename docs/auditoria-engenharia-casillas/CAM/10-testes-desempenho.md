# CAM 10: Testes e desempenho

Commit auditado: 0d5765b

Nada aqui foi validado em máquina real. "Passou" quer dizer: teste automático que rodou nesta auditoria, em Linux.

## 1. Resumo

- **Core: 3.575 testes, 3.573 passaram, 0 falharam, 2 desligados.** Tempo: 3 min 44 s, com 4 núcleos e outras tarefas rodando ao mesmo tempo.
- **STEP: 9 de 9 passaram. Tela do desktop: nenhum resultado** (precisa de Windows).
- Testes repetidos existem, mas são **três**, e somados custam menos de 0,1 s. Tirar não acelera nada. O tempo está em `AdaptiveTests`: 182 s dos 568 s somados.
- Maior falta: tela (App e Web), G-code Siemens de referência para operações 3D, chanfro, desbaste adaptativo e torno comum, e os casos em que o **próprio conferidor não vê o rápido** (item 6).
- Um dos dois testes desligados **passaria hoje**: o motivo escrito nele não vale mais.

## 2. Resultado real

| Projeto | Casos | Passou | Falhou | Desligado | Observação |
|---|---|---|---|---|---|
| `CncStudio.Core.Tests` | 3.575 | 3.573 | 0 | 2 | 313 classes |
| `CncStudio.Step.Tests` | 9 | 9 | 0 | 0 | cerca de 1 s |
| `CncStudio.App.Tests` | 8 previstos | sem resultado | sem resultado | | Abortou: não há tela. Usa mensagens do Windows (`RealWindow.cs:122-123`) |
| JavaScript `Dnc/dnc-porta.test.mjs` | 7 | 7 | 0 | 0 | rodado por mim, em cópia |
| Firmware `firmware/dnc-caixa/test` | 37 (177 conferências) | 37 | 0 | 0 | compilado e rodado por mim, em cópia |

### Os 20 mais lentos

Os testes rodam em paralelo com a máquina carregada. Use os números para comparar entre si, não como tempo absoluto.

| # | s | Teste |
|---|---|---|
| 1 | 44,4 | `AdaptiveTests.Concordante_sem_os_dois_sentidos_e_os_dois_com_ele` |
| 2 | 34,9 | `AdaptiveTests.Largura_de_corte_nunca_passa_da_carga` (ilha) |
| 3 | 28,8 | `PipelineTests.LargeProgramsStayFast` |
| 4 | 19,7 | `AdaptiveTests.Largura_de_corte…` (L) |
| 5 | 18,8 | `AdaptiveTests.Sobra_so_o_sobremetal…` (ilha) |
| 6 | 17,9 | `AdaptiveTests.Largura_de_corte…` (retângulo) |
| 7 | 16,5 | `CamResto3D01F1Tests.Topo_3_limpa_o_pe_da_calota_da_F1` |
| 8 | 16,0 | `F1EditTests.Trocar_o_diametro_da_T2…` |
| 9 | 14,5 | `CamNivelZ01Tests.Area_plana_fica_sem_corte…` |
| 10 | 14,0 | `F1EditTests.Apagar_o_bolsao_do_meio…` |
| 11 | 13,7 | `CamDesbasteVoltas01Tests.Esferica_e_toroidal…` (BullNose, 1) |
| 12 | 12,6 | `CamResto3D01F1Tests.Resto_do_desbaste_da_F1_vem_depois_do_acabamento` |
| 13 | 12,0 | `CamDesempenho01Tests.O_resto_so_refaz_quando…` |
| 14 | 11,9 | `AdaptiveTests.Borda_aberta_entra_por_fora…` |
| 15 | 10,2 | `AdaptiveTests.Largura_de_corte…` (círculo) |
| 16 | 9,8 | `CamSuperf01Tests.Nunca_corta_abaixo_da_sobra…` (BullNose) |
| 17 | 7,3 | `F1Tests.Trabalho_F1_gera_igual…` (F1-unico) |
| 18 | 6,7 | `CamVoxel01Tests.F1_num_trabalho_so…` |
| 19 | 6,0 | `CamResto01Tests.Campo_vazio_e_arquivo` |
| 20 | 5,7 | `F1Tests.Trabalho_F1_gera_igual…` (F1) |

Dos 3.575 casos, 100 passam de 1 s e somam 509 s dos 568 s. **O resto (97% dos casos) custa cerca de 59 s somados.**

## 3. O que os testes cobrem, por módulo

| Módulo | Coberto | Não coberto |
|---|---|---|
| Code: leitura e execução | Dialetos, ciclos, macro, arcos, compensação, programas de exemplo | Os casos do [CODE](../CODE/interpretador-gcode.md) marcados como falha |
| Simulação | Mapa de alturas, voxels, torno, comparação com a peça | Montagem do desktop (`GraphicsPanel.Rebuild`) |
| CAM fresa | Todas as operações têm teste (item 4) | Tela `JobView`, 9.501 linhas |
| CAM torno | Todas as operações têm teste | Tela `LatheJobView` |
| Assist | Planejadores, revisão, bibliotecas, morsa | Tela `AssistView`; os casos do [ASSIST](../ASSIST/README.md) |
| STEP | Leitura, unidade, vários corpos, erro | Windows com as DLLs retiradas |
| Arquivos | JSON do trabalho, banco e pacote; ida e volta | `AppSettings` (`config.json`) corrompido ou meio gravado |
| Conta | Regra local (`LicenseEvaluatorTests`) | `AccountApi`, `SessionVault`, `LicenseGate` |
| DNC | JavaScript e firmware, à mão | `SerialDncPort` |
| Web | Nada em C#; em JS só o `dnc.js` | `MainView`, `scene3d.js`, armazenamento |

## 4. O que os testes cobrem, por estratégia

"Referência" é o G-code gravado que o teste compara linha a linha.

| Estratégia | Referência Fanuc | Referência Siemens | Teste de percurso ou estoque | Situação |
|---|---|---|---|---|
| Contorno, bolsão, faceamento, furação (fresa) | sim | sim (`fresa-bloco-siemens`) | sim | Validada |
| Texto no cilindro | **não** | sim (`fresa-texto-cilindro`) | sim | Validada (Siemens) |
| 3+2 | sim (`fresa-3mais2`, F1-lateral, F1-unico) | não | sim, em voxels | Validada (Fanuc) |
| Chanfro | sim (F1) | **não** | `CamChamferTests` | Parcial |
| Desbaste adaptativo | sim (F1) | **não** | `AdaptiveTests` | Parcial |
| Resto 2D | sim (F1) | **não** | `CamResto01Tests` | Parcial |
| Desbaste e acabamento 3D | sim (F1) | **não** | `SurfaceRoughingTests`, `SurfaceFinishTests`, `CamSuperf01Tests` | Parcial |
| Nível Z | **não** | **não** | `CamNivelZ01Tests` | Parcial |
| Resto 3D | **não** | **não** | `CamResto3D01Tests`, `CamResto3D01F1Tests` | Parcial |
| Torneamento, face, furo, rosca, canal | sim (`torno-eixo`, T1) | **não**; só trechos em `LatheCamTests` e `LatheThreadCamTests` | sim | Validada (Fanuc) |
| Canal de face, sangramento | sim (T1, exemplos) | sim (`LatheExamplesTests.cs:32-54`) | sim | Validada |

"Parcial" aqui fala da **saída**: o percurso tem teste, mas o texto final não tem referência em todos os comandos. A lista de operações por referência foi feita por leitura dos trabalhos gravados.

### O que os testes fortes conferem de verdade

- `AdaptiveTests`: largura de corte até 1,1 × carga + 0,1 mm (linha 61), distância à parede (73), sobra até 2 mm² (86).
- `F1Tests` (`PecasTeste/F1Tests.cs:13-109`): G-code idêntico, sem rápido em diagonal, sem rápido no material, sem invasão da peça.
- `CamSobra01Tests`, `CamSuperf01Tests`, `CamNivelZ01Tests` e `CamDesbasteVoltas01Tests` usam a peça F2. Ela **não tem `.nc` de referência**.

## 5. Arquivos de referência

| Conjunto | Onde | Trabalhos |
|---|---|---|
| Teste mestre | `CamJobGoldenTests.cs:16-54` | 7 de fresa e 1 de torno; também salva, reabre e gera de novo |
| F1 | `PecasTeste/F1Tests.cs` | F1, F1-lateral, F1-unico |
| T1 | `PecasTeste/T1Tests.cs:12-51` | T1 |

**Cuidado:** com `F1_REGRAVAR=1` ou `T1_REGRAVAR=1` no ambiente, o teste **regrava a referência e compara com ela mesma**. Sempre passa (`F1Part.cs:42`, `F1Tests.cs:56-61`, `T1Part.cs:35`). O CI não define a variável.

## 6. Limite importante: o conferidor tem ponto cego

`F1Tests` exige `RapidNotes` vazio. Esse dado vem de `simulation.RapidCollisions` (`Cam/CamStockTimeline.cs:353`). Duas regras apagam a primeira descida:

1. O executor descarta os movimentos do primeiro bloco com Z depois do retorno à referência (`Execution/MachineExecutor.cs:243-249`).
2. O simulador só acusa rápido com índice maior que zero (`Simulation/MaterialSimulator.cs:297`).

Então "sem rápido no material" nos testes **não cobre a primeira descida depois de cada retorno à referência**. A comparação linha a linha protege só contra mudança, não prova que a descida é segura. A prova do defeito está em [06](06-simulacao-virtual.md).

## 7. Testes repetidos, desnecessários e desligados

Nada foi apagado. Só é "repetido" quando os dois conferem a mesma coisa.

### Repetidos

| Teste | Já conferido em | Por quê |
|---|---|---|
| `CamJobZeroTests.Referencias_com_zero_geram_o_texto_guardado_e_salvam_igual` (`CamJobZeroTests.cs:47-65`) | `CamJobGoldenTests.Fresa_antiga_abre_e_gera_o_mesmo_programa` (`CamJobGoldenTests.cs:18-42`) | Mesmos dois trabalhos, mesma comparação de G-code e de JSON |
| `TornoResto01Tests.T1_gera_o_mesmo_programa` (`TornoResto01Tests.cs:255-261`) | `T1Tests` (`PecasTeste/T1Tests.cs:12-51`) | Mesmo trabalho e mesmo `T1.nc`; só muda o banco, da memória ou do arquivo |
| `TornoRapido01Tests.Trabalho_de_referencia_segue_gerando` (`TornoRapido01Tests.cs:75-80`) | `CamJobGoldenTests.Torno_antigo_abre_e_gera_o_mesmo_programa` (`CamJobGoldenTests.cs:44-54`) | Só confere que gera; o outro confere que gera **igual** |

Sobreposição parcial, que não vale mexer: a igualdade de JSON em `LatheT5ZeroTests.cs:54-62` e "T1 sem rápido no material" em `Avisos01Tests.cs:129`, `TornoPerfil02Tests.cs:216` e `SimTorno01Tests.cs:112`.

Parecem repetidos e **não são**: `LatheTreeTests.cs:42` e `Torno3D01Tests.cs:208` comparam com `T1.nc`, mas por outra rota (árvore de operações e peça em STL).

### Sem conferência útil

| Teste | Problema | Evidência |
|---|---|---|
| `CodeTorno01Tests.Tempo_da_T1_pela_pastilha` | Não tem nenhum `Assert`: só escreve o tempo | `CodeTorno01Tests.cs:101-115` |
| `CamStockTimelineTests.Medida_de_tempo_e_memoria` | Mede e escreve. Só confere que cada operação da 1ª parte terminou; a parte em voxels não confere nada. Custa 2,3 s | `CamStockTimelineTests.cs:277-308` |
| `CamSuporte01Tests.F1_inteira_confere_em_tempo_razoavel` | O nome promete tempo, mas o tempo não é conferido. O resultado do porta-ferramenta é, e isso é útil | `CamSuporte01Tests.cs:75-88` |

### Desligados

| Teste | Motivo escrito | Situação hoje |
|---|---|---|
| `T1Tests.Trabalho_T1_sem_rapido_no_material` (`T1Tests.cs:84`) | "o simulador do torno só corta na fatia da ponta" | **Motivo vencido.** Rodei o mesmo corpo em `provas/D/skips`: 0 rápidos no material. Passaria |
| `T1EditTests.Rosca_sem_canal_de_alivio_avisa` (`T1EditTests.cs:79`) | sugestão: rosca sem alívio não avisa | Continua válido: `build.Warnings` não avisa. O Validar tem outra conferência (`Cam/LatheJobValidation.Reach.cs:85-134`), que nesse caso responde "Ok: Rosca com alívio", embora não haja canal |

O resumo do CI **esconde os desligados**: ele lê `notExecuted` (`ci.yml:49`), e o arquivo de resultado traz `notExecuted="0"` mesmo com dois desligados.

## 8. Desempenho

| Teste | Limite conferido |
|---|---|
| `ProgramDiffTests.cs:74-76` | menos de 2 s |
| `AdaptiveTests.cs:129-136` | menos de 6 s |
| `CamStockCompareTests.cs:274-281` | até 5 s |
| `CamJobValidationTests.cs:106-110` | menos de 60 s |
| `PipelineTests.cs:189-208` | menos de 120 s e proporção menor que 15 |

São limites largos: pegam travamento, não lentidão. Não há histórico de tempos. `CamDesempenho01Tests` confere que a memória de resultados é usada e dá o mesmo percurso, não o tempo. Não há medida de tempo de tela, de quadros por segundo nem de memória.

## 9. Cobertura de linhas

**Medida parcial.** A coleta com a suíte inteira passou de 18 minutos e foi interrompida, porque a coleta deixa os cálculos pesados muito mais lentos. O número abaixo vem de 3.438 dos 3.575 casos: ficaram fora 13 classes lentas (`AdaptiveTests`, `CamNivelZ01Tests`, `PipelineTests`, `F1EditTests`, `CamDesbasteVoltas01Tests`, `CamResto3D01F1Tests`, `CamAnel01Tests`, `CamResto01Tests`, `CamDesempenho01CutterTests`, `F1Tests`, `CamSuperf01Tests`, `CamDesempenho01Tests`, `CamVoxel01Tests`). **A cobertura real é igual ou maior.**

Nessa coleta, 1 caso falhou (`ArmarioExemploTests`) por falta de uma pasta de exemplos na minha cópia. Na execução oficial ele passou.

**Core: 29.213 de 32.000 linhas executáveis, 91,3%.** Linha coberta quer dizer que ela rodou, não que o resultado foi conferido.

| Pasta | Coberto | Pasta | Coberto |
|---|---|---|---|
| `Cam3D` | 71,9% (ver abaixo) | `Setup` | 93,4% |
| `Geometry` | 80,4% | `Editing` | 93,5% |
| `Dialects` | 84,2% | `Scene` | 95,0% |
| `Execution` | 89,3% | `Assist` | 96,1% |
| `Academy` | 89,8% | `Optimizer` | 96,7% |
| `Account` | 92,8% | `Trajectory` | 96,8% |
| `Cam` | 93,3% | `Rendering` | 97,6% |
| `Simulation` | 93,3% | `Generators` | 97,9% |

- `Cam3D` está baixo **por causa do corte**: `SurfaceZLevels.cs`, `SurfaceRoughLoops.cs` e `SurfaceFollowPass.cs` aparecem com 0%, e os testes do nível Z e do desbaste em voltas são justamente os que ficaram fora. Não é prova de falta de teste.
- Menores sem ligação evidente com o corte: `Execution/PathPostProcessing.cs` 76,7% (compensação de raio, onde a auditoria do Code achou falhas), `Simulation/VoxelSimulator.cs` 77,6%, `Dialects/McsTranslator.cs` 82,3%.
- App e Web: 0% por construção. Nenhum teste que rodou aqui chama esses projetos.

Como repetir: `Microsoft.CodeCoverage` 17.14.1, já no cache local, em `provas/D/cov` (configuração `cov.runsettings`, soma em `merge.py`). Nada foi instalado no repositório.

## 10. O que roda no CI

| Fluxo | Quando | Testes | Publicação |
|---|---|---|---|
| `previa.yml` | `fase-*`, `ajuste-*`, `ext-*`, `dev` | só Core | web e Windows dependem dos testes (`:29`, `:60`) |
| `ci.yml` | `main` | só Core | instalador depende da compilação e dos testes (`:99`); **a web não depende** (`:177`, sem `needs`) |

- No `main`, a versão web pode ir ao ar **mesmo com teste falhando**.
- Nunca rodam no CI: STEP, tela, JavaScript e firmware. `dotnet test` usa a `.sln`, que só tem o Core.Tests.
- As fotos da tela não barram nada (`continue-on-error`, `ci.yml:60`).
- Divergência: um comentário fala em artefato por 14 dias (`previa.yml:107`), mas o valor é 3 (`previa.yml:79`).

## 11. Casos de teste para o que falta

"Obtido" só aparece quando rodei. Os demais são propostas, sem resultado conhecido.

| # | Entrada | Passos | Esperado | Obtido hoje |
|---|---|---|---|---|
| T1 | Bruto 100 × 60 × 40, T1 Ø10, `G0 A90.`, `G0 Z-10.`, `G1 X40.`, sem perfil de máquina | Analisar e simular como o desktop faz | Remover material ou avisar que não simulou | Remove 0, 0 rápidos, e o aviso diz que simula em voxels (`provas/D/rotary`) |
| T2 | Trabalho de fresa, bruto com topo em Z+5, um furo, aproximação Z2, Z seguro 3 | Gerar e validar | Acusar o rápido no bruto | Ver [06](06-simulacao-virtual.md) |
| T3 | Trabalho F1 em Siemens | Gerar e comparar com referência revisada por pessoa | Texto igual | Não existe referência |
| T4 | Trabalho F2, nível Z e resto 3D, Fanuc e Siemens | Idem | Texto igual | Não existe referência |
| T5 | `config.json` cortado no meio | Abrir e fechar o programa | Avisar e guardar o arquivo ruim | Pela leitura, volta ao padrão sem avisar e grava por cima (`AppSettings.cs:368-402`) |
| T6 | Mesmo programa e mesmo bruto | Simular por `SimulationFactory.Create` e pelo `GraphicsPanel` | Mesmo volume e mesmas colisões | Não medido |
| T7 | Placa em STEP | Rodar `Step.Tests` no Windows, a partir do `.exe` publicado | 9 de 9 | Não executado |
| T8 | Peça T1 sem a operação "CANAL ALIVIO" | Validar | Não dizer "com alívio" | Diz "Ok: Rosca com alívio" |

## 12. Ideias para o TO-BE

1. Corrigir o ponto cego do item 6 **antes** de criar mais testes que dependem dele.
2. Fazer a publicação web do `main` depender dos testes.
3. Religar o teste vencido da T1.
4. Pôr no CI os testes de STEP, JavaScript e firmware, que são rápidos.
5. Criar referências Siemens da F1 e da T1, e referências da F2.
6. Se o tempo incomodar, começar por `AdaptiveTests` (peças menores com os mesmos limites), não pelos repetidos.

## Questões pendentes

- Testes de tela no Windows: sem resultado nesta auditoria.
- Tempo da suíte com a máquina livre: não medido.
- Cobertura com a suíte completa, principalmente de `Cam3D`: não medida.
- Os testes não dizem se o G-code é aceito por um comando real.
