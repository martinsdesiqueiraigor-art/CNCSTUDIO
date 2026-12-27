# 02 · Catálogo de estratégias

Commit auditado: 0d5765b

Outros documentos do bloco: [motor geométrico](03-motor-geometrico.md) · [fundamentos matemáticos](04-fundamentos-matematicos.md) · [encadeamento e validação](09-encadeamento-validacao.md). Estoque e simulação: [estoque evolutivo](05-estoque-evolutivo.md) e [simulação virtual](06-simulacao-virtual.md).

**Como ler o estado.** "Validada" quer dizer que um teste automático passou nesta rodada (suíte do Core: 3573 passaram, 0 falharam, 2 pulados; Step: 9 passaram). **Nenhuma estratégia foi validada em máquina real.** "Parcial" diz em que caso funciona. Um teste verde não cobre os defeitos listados: os casos A1, A2 e A3 abaixo foram achados com programas próprios desta auditoria e nenhum teste os pega.

**Tela.** As operações da fresa nascem em `src/CncStudio.Core/Cam/CamPalette.cs:47-94` (faixa) e são editadas em `src/CncStudio.App/Modules/JobView.Props.cs`. As do torno nascem em `src/CncStudio.Core/Cam/LatheJob.cs:918-938` (`LatheJobInfo.NewKinds` e `AddedKinds`).

## Tabela-resumo

| # | Estratégia | Estado | Chega ao usuário? | Usa o estoque da operação anterior no cálculo? |
|---|---|---|---|---|
| F1 | Faceamento | Validada | Sim | Só o topo, e só com "começar no material" |
| F2 | Contorno (fora, dentro, na linha) | Parcial (defeitos A1 e A2) | Sim | Só o topo, e só com "começar no material" |
| F3 | Bolsão em anéis | Parcial (defeitos A1 e A2) | Sim | Só o topo, idem |
| F4 | Bolsão em zigue-zague | Validada | Sim | Só o topo, idem |
| F5 | Bolsão de dentro para fora | Validada | Sim | Só o topo, idem |
| F6 | Bolsão em espiral | Validada | Sim | Só o topo, idem |
| F7 | Bolsão com ilhas | Validada | Sim | Só o topo, idem |
| F8 | Bolsão com lado aberto | Parcial | Sim (peça 3D) | Não: usa o bruto inicial |
| F9 | Desbaste adaptativo 2D | Validada | Sim | Só o topo, idem |
| F10 | Desbaste de resto 2D | Validada | Sim | **Sim**, mapa de alturas simulado |
| F11 | Chanfro com fresa em V | Validada | Sim | Não |
| F12 | Furação (G81, G82, G83, G73) | Parcial (defeito C2 nos furos do 3D) | Sim | Não |
| F13 | Macho e mandrilhar (G84, G85, G86, G89) | Parcial (só Fanuc) | Sim, dentro de Furação | Não |
| F14 | Furação reconhecida | Parcial (defeito C2) | Sim (peça 3D) | Não |
| F15 | Desbaste 3D em linhas | Parcial | Sim | Não |
| F16 | Desbaste 3D em voltas | Validada | Sim | Não: parte do bruto inicial |
| F17 | Passada na superfície (dentro do desbaste) | Validada | Sim | Não |
| F18 | Acabamento 3D por varredura | Parcial (defeito A3) | Sim | Não |
| F19 | Acabamento 3D em nível Z | Validada, com limites | Sim | Não |
| F20 | Resto 3D | Validada | Sim | **Sim**, sobra simulada contra a peça |
| R1 | Face girada (4º eixo) | Parcial | Sim | Não |
| R2 | 3+2 em mesa dupla | Experimental | Sim | Não |
| R3 | Texto enrolado no cilindro | Validada | Sim | Não |
| T1 | Torneamento externo e interno | Parcial (defeito A1) | Sim | Não: Ø do bruto digitado |
| T2 | Só o resto (torno) | Validada | Sim | **Em parte**: ângulo da pastilha anterior, não estoque |
| T3 | Faceamento de torno | Validada | Sim | Não |
| T4 | Furação axial | Validada | Sim | Não |
| T5 | Rosca | Validada | Sim | Não |
| T6 | Canal externo e interno | Validada | Sim | Não |
| T7 | Canal de face | Validada; o código avisa que nunca rodou em máquina | Sim | Não |
| T8 | Sangramento | Validada; idem | Sim | Não |
| M1 | Geradores do módulo Macro (9) | Validada | Sim, fora do CAM | Não |
| L1 | Aba "Modelo 3D" (varredura e níveis avulsos) | Legada, mas ainda acessível | Sim, em "Mais" | Não |
| L2 | `FacePocket.Build`, `FaceDrilling.Build` | Legada: só testes chamam | Não | Não |
| X1 | Ranhura | Ausente no CAM (botão "em breve") | Não | n/a |

### O estoque por operação, com prova

Só três caminhos levam o material que sobrou para dentro do cálculo da trajetória:

1. **Resto 2D**: `src/CncStudio.Core/Cam/CamStockTimeline.cs:276-280` chama `RestInMaterial`, que preenche `PocketParams.RestMaterial`.
2. **Resto 3D**: `src/CncStudio.Core/Cam/CamStockTimeline.cs:281-286` chama `Rest3DInMaterial`.
3. **"Começar no material"**: `src/CncStudio.Core/Cam/CamStockTimeline.cs:297-301` chama `StartInMaterial`. Só baixa o topo e recalcula os passes; não muda o desenho da trajetória. Vale para faceamento, contorno e bolsão (`src/CncStudio.Core/Cam/CamStockStart.cs`, classe `CamStockStart`).

`CamJobBuilder.InOrder` (`src/CncStudio.Core/Cam/CamJob.cs:485-489`) lista exatamente esses três casos. Em todas as outras operações o programa é igual, exista ou não operação antes. A simulação usa o estoque de todas, mas isso é conferência, não cálculo.

## Fresamento 2.5D

Pontos comuns, para não repetir:

- **Parâmetros comuns**: ferramenta (T, F, Ø, rotação, avanço no plano, avanço de descida) e alturas (Z seguro, aproximação, topo, fundo, passe em Z): `CamTool` e `CamLevels`, `src/CncStudio.Core/Cam/ToolPath.cs`.
- **Passes em Z**: partes iguais, nunca maiores que o passe digitado (`CamLevels.Depths`).
- **Colisões no cálculo**: só o corte da ferramenta contra o contorno. Haste, porta-ferramenta e fixação não entram no cálculo. O porta-ferramenta é conferido depois, na simulação (`src/CncStudio.Core/Cam/CamWarnings.Simulated.cs:141`), e só avisa.
- **Saída**: `CamOperation` (lista de `ToolMove` ou `DrillCycle`), escrita por `CamPost` em Fanuc ou Siemens.

### F1 · Faceamento
- **Classes**: `CamOperations.Facing`, `src/CncStudio.Core/Cam/Operations.cs:113-169`.
- **Estado**: Validada. `CamOperationsTests.FaceamentoCobreAPeca` confere a cobertura; `CamPostTests.FaceamentoSimuladoIgualAoGerado` confere que o programa lido é o percurso gerado.
- **Entrada**: contorno do desenho ou face do 3D. Só a **caixa retangular** do contorno é usada (`src/CncStudio.Core/Cam/CamJob.cs:777-779`).
- **Parâmetros**: passo lateral em % do Ø.
- **Algoritmo**: zigue-zague em X; número de linhas arredondado para cima.
- **Entrada e saída**: desce fora da peça, a raio + 2 mm da borda.
- **Limitações**: não segue o contorno real; peça redonda ou em L é fresada como retângulo. Só em X. Sem direção única (só concordante).

### F2 · Contorno
- **Classes**: `CamOperations.Contour` (`src/CncStudio.Core/Cam/Operations.cs:173-201`), `AppendContour` (`:291-399`), `AppendRampedLaps` (`:409-464`), `Contour.OffsetLeft` (`src/CncStudio.Core/Cam/Contour.cs:123`).
- **Estado**: Parcial. `CamOperationsTests.ContornoPorForaFicaFora`, `ContornoPorDentroFicaDentro` e `ContornoComArcosFicaCoerente` conferem o lado; `CamRampaCont01Tests.Rampa_desce_inclinada_sem_mergulho_abaixo_do_passe_anterior` confere a rampa. Falha em dois casos provados: **A1** (arco minúsculo vira volta inteira) e **A2** (arco de entrada invade a parede oposta).
- **Entrada**: contorno **fechado** (`src/CncStudio.Core/Cam/Operations.cs:293`). Linha aberta do DXF não pode ser usinada.
- **Parâmetros**: lado, concordante ou discordante, G41/G42 no comando, sobremetal, raio de entrada, ângulo da rampa.
- **Algoritmo**: deslocamento exato de retas e arcos pelo raio mais o sobremetal; canto externo ganha arco. Uma volta por passe em Z.
- **Entrada e saída**: quarto de círculo com o raio digitado, no meio do trecho mais longo. Descida vertical ou em rampa pelo próprio percurso (até 45°, `:402`).
- **Limitações**: um só passe lateral; sem sobreposição na saída; sem prender com abas; **sem conferir o arco de entrada contra o resto da peça**; sem aviso nesse caso.

### F3 · Bolsão em anéis (de fora para dentro)
- **Classes**: `CamOperations.Pocket` (`src/CncStudio.Core/Cam/Operations.cs:484-607`), `PocketRings.Complete` (`src/CncStudio.Core/Cam/PocketRings.cs:43`).
- **Estado**: Parcial. `CamOperationsTests.BolsaoFicaDentroECobre` e `CamAnel01Tests.Bolsao_que_se_divide_limpa_todas_as_partes` conferem parede e cobertura. Falha nos casos A1 e A2.
- **Parâmetros**: passo lateral (% do Ø), sobremetal, raio de entrada, entrada em Z.
- **Algoritmo**: deslocamentos sucessivos do contorno para dentro; onde o bolsão se divide, cada parte ganha seus anéis. Uma grade confere o que sobrou no fundo e avisa (`src/CncStudio.Core/Cam/PocketRings.cs:310`).
- **Entrada em Z**: rampa de uma volta (padrão), rampa com ângulo, hélice, mergulho reto ou pré-furo (`src/CncStudio.Core/Cam/PocketOptions.cs:7-23`). Hélice que não cabe vira rampa com aviso.
- **Limitações**: acabamento da parede só no último Z. **O pré-furo não confere Ø nem profundidade do furo** (achado A6).

### F4 · Bolsão em zigue-zague
- **Classes**: `CamOperations.PocketLinesCore`, `src/CncStudio.Core/Cam/PocketIslands.cs:119-320`.
- **Estado**: Validada. `CamPocketOptionsTests.Zigue_zague_limpa_com_passes_retos_e_o_contorno`.
- **Algoritmo**: volta nas paredes e ilhas, depois linhas em X entre elas. Limitação: só na direção X.

### F5 · Bolsão de dentro para fora
- **Classes**: `CamOperations.PocketWithOptions`, `src/CncStudio.Core/Cam/PocketOptions.cs:84`; estratégia `PocketStrategy.Parallel`.
- **Estado**: Validada. `CamPocketOptionsTests.De_dentro_para_fora_termina_na_parede_e_fica_na_area_livre`; `CamAnel01Tests.De_dentro_para_fora_nao_atravessa_a_parede_no_bolsao_que_se_divide`.
- **Limitações**: exige escolher a entrada; com ilhas, avisa que usa outro caminho.

### F6 · Bolsão em espiral
- **Classes**: `SpiralPass`, `src/CncStudio.Core/Cam/PocketOptions.cs:134`.
- **Estado**: Validada. `CamAnel01Tests.De_dentro_para_fora_tambem_limpa_o_centro` mede a sobra (até 0,05) e `De_dentro_para_fora_nao_atravessa_a_parede_no_bolsao_que_se_divide` confere a parede; os dois rodam com a espiral.
- **Algoritmo**: liga os anéis numa curva única em vez de saltar entre eles.

### F7 · Bolsão com ilhas
- **Classes**: `FindIslands`, `PocketWithIslands`, `src/CncStudio.Core/Cam/PocketIslands.cs:6,98`; `CamJobBuilder.AutoPocket`, `src/CncStudio.Core/Cam/CamJob.cs:681-727`.
- **Estado**: Validada. Classe `PocketIslandsTests`; `CamIslandsAutoTests.Bolsao_fechado_pino_e_ilha_e_furo_do_fundo_nao`.
- **Limitações**: ilha perto demais da parede dá erro (não gera). A altura da ilha não conta: todas são tratadas como paredes até o topo.

### F8 · Bolsão com lado aberto
- **Classes**: `src/CncStudio.Core/Cam/PocketOpenSides.cs`; corte do bruto em `CamJobBuilder.StockSection`, `src/CncStudio.Core/Cam/CamJob.cs:733-756`.
- **Estado**: Parcial. `CamAberto01Tests.Lado_sem_parede_vai_ate_o_bruto_e_as_paredes_ficam`. Vale para bruto em bloco, cilindro e tubo; bruto em STEP devolve nulo.

### F9 · Desbaste adaptativo 2D
- **Classes**: `CamOperations.AdaptivePocket` (`src/CncStudio.Core/Cam/Adaptive.cs:41-124`), `AdaptiveLevel` (`:265`), `TryStep` (`:497`), `AdaptiveGrid` (`:622`).
- **Estado**: Validada. `AdaptiveTests.Largura_de_corte_nunca_passa_da_carga`, `Nunca_invade_parede_nem_ilha`, `Sobra_so_o_sobremetal_e_onde_a_ferramenta_nao_alcanca`.
- **Parâmetros**: carga ótima (até 50% do Ø), raio mínimo, dois sentidos, sobremetal na parede e no fundo, hélice.
- **Algoritmo**: anda numa grade; em cada passo mede o material novo em 65 direções para cada lado, de 2° em 2°, e escolhe a que fica perto de 85% da carga. Depois ajusta retas e arcos (0,01 mm). Fórmulas no [documento 04](04-fundamentos-matematicos.md).
- **Entrada**: hélice, pré-furo ou por fora na borda aberta.
- **Limitações**: raio mínimo é preferência, não garantia (`:507`). Avanço constante, sem correção pelo engajamento. Só 2D.

### F10 · Desbaste de resto 2D
- **Classes**: o mesmo motor, com `RestMask` (`src/CncStudio.Core/Cam/Adaptive.cs:736`) e `src/CncStudio.Core/Cam/RestStock.cs`.
- **Estado**: Validada. `CamResto01Tests.Resto_corta_so_os_cantos_que_a_fresa_grande_deixou`, `Resto_desce_sempre_no_limpo`.
- **Estoque**: usa o bruto simulado depois das operações anteriores. Sem ele, não gera (`Sem_bruto_por_operacao_o_resto_nao_gera`).
- **Limitações**: precisa de mapa de alturas. Bruto STEP ou face girada (voxels) não serve.

### F11 · Chanfro
- **Classes**: `CamOperations.Chamfer`, `ChamferOffset`, `src/CncStudio.Core/Cam/Operations.cs:207-288`.
- **Estado**: Validada. `CamChamferTests.Ponta_na_aresta_quando_a_profundidade_fecha_a_largura`, `Ponta_mais_funda_afasta_o_eixo_da_aresta_por_fora_e_por_dentro`.
- **Limitações**: um passe só; considera ponta afiada; largura constante; usa o mesmo arco de entrada do contorno (mesmo risco do A2, não medido aqui).

## Furação

### F12 · Furação em ciclo fixo
- **Classes**: `CamOperations.Drilling` (`src/CncStudio.Core/Cam/Operations.cs:682-723`), `CamPost.Drilling` (`src/CncStudio.Core/Cam/CamPost.cs:490-556`).
- **Estado**: Parcial. Pelo desenho funciona. No furo escolhido no 3D com material acima dele, o achado **C2** (bloco Assist, não refeito aqui) mostra aproximação dentro da peça. `CamPostTests.FuracaoSiemensEFanucTodosOsCiclosSimulam`; `CamFuro02Tests.Ponta_passa_fura_ate_fundo_menos_ponta_menos_saida`.
- **Entrada**: círculos do desenho (só círculo inteiro de um arco, `HolesFromCircles`, `:640`) ou furos do 3D.
- **Ordem**: vizinho mais próximo a partir da origem (`OrderNearest`, `:655`).
- **Saída**: Fanuc G98 com G81/G82/G83/G73; Siemens `MCALL CYCLE81/82/83`.
- **Limitações**: sem desvio de grampos entre furos além do Z seguro; no DXF, a operação sem contorno escolhido fura **todos** os círculos.

### F13 · Macho e mandrilhar
- **Estado**: Parcial. Fanuc: `DrillingCycleTests.G84EG85SobemEmAvanco` confere a **leitura** do ciclo pelo simulador. No Siemens o trabalho recusa (`src/CncStudio.Core/Cam/CamJob.cs:364-366`).
- **Divergência**: a faixa mostra Macho e Mandrilhar como "em breve" (`src/CncStudio.Core/Cam/CamPalette.cs:81-82`), mas os dois já funcionam no campo "Ciclo" da Furação (`src/CncStudio.App/Modules/JobView.Props.cs:432`).
- **Limitação**: não existe campo de passo. O avanço é digitado e ninguém confere se é passo × rotação (`src/CncStudio.Core/Cam/Operations.cs:705-708`).

### F14 · Furação reconhecida
- **Classes**: `HoleRecognizer.Recognize`, `src/CncStudio.Core/Cam3D/HoleRecognizer.cs:34`.
- **Estado**: Parcial, pelo mesmo C2. `HoleRecognizerTests.Seis_furos_iguais_passantes_viram_um_grupo`, `Furo_com_degrau_fica_de_fora_com_a_razao`.
- **Limitações**: só furo vertical simples. Degrau, escareado, fundo cônico e furo inclinado ficam de fora, com o motivo.

## Fresamento 3D

Entrada comum: a **malha** da peça (STL ou STEP já triangulado), `CamSurface3D.Build`, `src/CncStudio.Core/Cam/Surface3D.cs:119-205`. Amostragem de 0,5 mm (`SampleStep`). Limite opcional por contorno.

### F15 · Desbaste 3D por níveis, em linhas
- **Classes**: `SurfaceRoughing.Run` e `Lines`, `src/CncStudio.Core/Cam3D/SurfaceRoughing.cs:42,141-228`.
- **Estado**: Parcial. `SurfaceRoughingTests.Cupula_corta_so_nos_niveis_e_nunca_abaixo_do_modelo_mais_a_sobra`; `Cam3D01Tests.Desbaste_com_topo_nunca_desce_abaixo_da_cupula_mais_a_sobra`.
- **Ferramentas**: topo, toroidal ou esférica.
- **Algoritmo**: em cada nível, corta as linhas em X onde a altura mínima da ponta fica abaixo do nível.
- **Entrada**: **descida vertical em avanço no começo de cada trecho** (`:205-207`). Em cavidade fechada isso é mergulho no material cheio (achado A9).
- **Limitações**: nível plano (não acha faces planas entre níveis); não usa o estoque anterior.

### F16 · Desbaste 3D em voltas no contorno
- **Classes**: `src/CncStudio.Core/Cam3D/SurfaceRoughLoops.cs`, `LoopPath.cs`, `LoopGrid.cs`.
- **Estado**: Validada. `CamDesbasteVoltas01Tests.Nunca_passa_da_peca_com_a_sobra_nem_entre_os_pontos`, `Area_fechada_entra_em_rampa_no_angulo_digitado`.
- **Entrada**: por fora do bruto quando há lado aberto; rampa no ângulo digitado; a prumo com aviso quando não cabe.
- **Estoque**: mapa próprio do bruto **inicial**; não vê o que outra operação já tirou.

### F17 · Passada na superfície
- **Classes**: `src/CncStudio.Core/Cam3D/SurfaceFollowPass.cs`.
- **Estado**: Validada. `CamSuperf01Tests.Na_F2_a_calota_fica_com_menos_sobra_sem_corte_alem_da_peca`.
- **Papel**: opção do desbaste que tira os degraus. Confere entre as amostras (erro de corda 0,01 mm).

### F18 · Acabamento 3D por varredura
- **Classes**: `SurfaceFinish.Raster`, `src/CncStudio.Core/Cam3D/SurfaceFinish.cs:27-167`; `DropCutter`, `src/CncStudio.Core/Cam3D/DropCutter.cs`.
- **Estado**: Parcial. `SurfaceFinishTests.Varredura_nunca_fica_abaixo_do_modelo` confere **só os pontos gerados**, numa esfera lisa. Entre os pontos, junto de parede em pé, a esfera entra na peça: até 0,33 mm medido (achado **A3**).
- **Entrada**: peça inteira, limite ou faces escolhidas (`CamFace3D01Tests.Corta_so_na_calota_ate_a_borda_e_sem_entrar_na_peca`).
- **Parâmetros**: passo lateral e tolerância.
- **Algoritmo**: linhas em X; altura da ponta por contato exato da esfera com vértice, aresta e face; simplificação de pontos.
- **Limitações**: só fresa esférica; só direção X; sobe à aproximação entre linhas; só a esfera é conferida (haste não).

### F19 · Acabamento 3D em nível Z
- **Classes**: `SurfaceFinish.ZLevels` (`src/CncStudio.Core/Cam3D/SurfaceFinish.cs:173`), `src/CncStudio.Core/Cam3D/SurfaceZLevels.cs:84`.
- **Estado**: Validada. `CamNivelZ01Tests.Voltas_ficam_ate_o_passo_em_Z_e_ate_o_passo_lateral`, `Dentro_de_um_limite_nao_sai_dele_e_nao_corta_parede_em_pe`, `Calota_fica_com_menos_de_10_mm3_de_sobra_e_sem_corte_na_peca`.
- **Algoritmo**: curvas de nível da altura da ponta; voltas extras nas partes rasas.
- **Limitações**: só fresa esférica. **Parede em pé não é cortada** (`:110`) e **área plana não é cortada** (`:115`); os dois casos avisam.

### F20 · Resto 3D
- **Classes**: `CamRest3D` (`src/CncStudio.Core/Cam/Surface3D.cs:288-517`), `SurfaceRest.Run` e `Predict` (`src/CncStudio.Core/Cam3D/SurfaceRest.cs:185,276`).
- **Estado**: Validada. `CamResto3D01Tests.Segunda_fresa_corta_so_o_que_a_primeira_deixou_e_a_origem_recalcula`, `Previsao_por_fresa_bate_com_as_medidas_da_ficha`.
- **Entrada**: a sobra medida depois de uma operação 3D de origem.
- **Limitações**: não vale em face girada (`src/CncStudio.Core/Cam/Surface3D.cs:146`); o usuário escolhe as fresas.

## 4º eixo e 3+2

### R1 · Face girada
- **Classes**: `RotaryIndexing.Place`, `PlaceDrill`, `src/CncStudio.Core/Cam/RotaryIndexing.cs:112-190`.
- **Estado**: Parcial. `RotaryIndexingTests.Translada_para_a_face_e_sobe_antes_de_girar`. Vale para A ou B na mesa, no modo calculado.
- **Algoritmo**: gera a operação plana e a desloca para a face, com um giro antes.
- **Limitações**: a altura do giro não considera a quina da barra (achado A5). Só mesa; cabeçote é recusado.

### R2 · 3+2 em mesa dupla
- **Classes**: `RotaryIndexing.PlaceTilted`, `src/CncStudio.Core/Cam/RotaryIndexing.cs:28-106`.
- **Estado**: Experimental. `RotaryTiltedTests.Gira_C_e_depois_A_na_altura_segura_e_translada_para_a_face` e `Simulador_com_C_a_matriz_e_o_contrario_de_ToPart` passaram; o próprio código escreve "não verificado em máquina" em toda operação.
- **Limitações**: só `FiveAxisTableTable`; posição da face digitada, não lida do 3D; sem G68.2 nem CYCLE800 no modo calculado.

### R3 · Texto enrolado
- **Classes**: `RotaryWrap.Engrave`, `src/CncStudio.Core/Cam/RotaryWrap.cs:20-112`.
- **Estado**: Validada. `RotaryWrapTests.AvancoCorrigidoFazASuperficieAndarNoAvancoPedido`, `PontosNaPecaParadaFicamNoCilindroComOComprimentoDeArcoCerto`.
- **Limitações**: só texto em traço único. Não enrola contorno nem bolsão. O aviso sobre o zero de Z contradiz o código (achado A10).

Eixo contínuo de 4 ou 5 eixos (fora do texto): **ausente**.

## Torneamento

Pontos comuns: perfil em (Z, raio); aproximação por ponto seguro conferido contra a barra (`LatheSafePoint`, `src/CncStudio.Core/Cam/LatheJob.cs:560-599`). Nenhum cálculo usa o estoque simulado; `LatheStockTimeline` só mostra (`src/CncStudio.Core/Cam/LatheStockTimeline.cs:18-21`).

### T1 · Torneamento externo e interno
- **Classes**: `LatheOperations.Turning` (`src/CncStudio.Core/Cam/Lathe.cs:279-470`), `LatheNoseCompensation.Apply` (`src/CncStudio.Core/Cam/LatheNoseCompensation.cs:79`), `LathePost.Cycle` (`src/CncStudio.Core/Cam/LathePost.cs:315`).
- **Estado**: Parcial. `LatheCamTests.TorneamentoExternoNaoEntraNoPerfilEAcabaNele`, `TornoTnr01Tests.Centro_do_raio_anda_sempre_a_R_do_perfil_da_T1`. Falha no caso A1 (arco minúsculo da compensação).
- **Parâmetros**: Ø do bruto ou pré-furo, passe, recuo, sobremetal em X e Z, avanços, compensação (nenhuma, computador, comando), rebaixo, trechos, prolongamentos.
- **Saída**: Fanuc G71 e G70; Siemens CYCLE95 com contorno no fim. **O desbaste é calculado pelo comando**, não pelo CAM.
- **Limitações**: o perfil só anda rumo à placa; sem ciclo de face (G72) nem repetição de perfil (G73).

### T2 · Só o resto
- **Classes**: `LatheRest.Of`, `src/CncStudio.Core/Cam/LatheRest.cs:28-64`; `LatheReach`, `src/CncStudio.Core/Cam/LatheReach.cs`.
- **Estado**: Validada. `TornoResto01Tests.So_o_resto_corta_so_a_faixa_do_rebaixo`.
- **Como calcula**: ângulo que a pastilha anterior alcança (180° − κ − ε − 2°). É geometria do perfil, não material simulado.

### T3 · Faceamento
`LatheOperations.Facing`, `src/CncStudio.Core/Cam/Lathe.cs:479-518`. Validada: `LatheCamTests.FaceamentoChegaNaFaceEOCentro`. Movimentos simples.

### T4 · Furação axial
`LatheOperations.Drilling`, `src/CncStudio.Core/Cam/Lathe.cs:521-557`. Validada: `LatheCamTests.FuracaoAxialChegaNoFundo`. Bicada em movimentos simples, no centro.

### T5 · Rosca
`LatheOperations.Threading`, `src/CncStudio.Core/Cam/Lathe.cs:560-607`; saída G76 ou CYCLE97 (`src/CncStudio.Core/Cam/LathePost.cs:229-249`). Validada pela classe `LatheThreadCamTests`. Limitações: 60° fixo na saída, uma entrada, sem rosca cônica.

### T6 · Canal externo e interno
`LatheOperations.Grooving`, `src/CncStudio.Core/Cam/Lathe.cs:615-744`. Validada pela classe `LatheGrooveCamTests`. Mergulhos a cada 80% da largura. Limitação: canal reto, sem raio nem chanfro no fundo.

### T7 · Canal de face
`LatheFaceGrooving.Build`, `src/CncStudio.Core/Cam/LatheFaceGroove.cs:26-142`. Validada: `LatheFaceGrooveTests.Percurso_fica_dentro_do_canal_e_chega_ao_fundo`, `Fanuc_e_Siemens_fazem_os_mesmos_movimentos`. Confere a faixa de Ø do bedame.

### T8 · Sangramento
`LatheParting.Build`, `src/CncStudio.Core/Cam/LatheParting.cs:27-106`. Validada: `LathePartingTests.Corta_no_Z_ate_o_diametro_final_com_avanco_reduzido_no_fim`. Sempre a última operação.

## Módulo Macro, telas antigas e código sem uso

- **M1**: geradores em `src/CncStudio.Core/Generators/`: círculo de furos, grade, bolsão retangular, bolsão circular, faceamento, rasgo, furo helicoidal, rosca helicoidal e texto. Validada pelas classes `GeneratorTests`, `MoreGeneratorsTests` e `SiemensGeneratorTests`. Não entram na árvore do trabalho nem no estoque por operação.
- **L1**: `src/CncStudio.App/Modules/ModelView.cs:353,421`, aberta por "Mais ▾" (`src/CncStudio.App/Modules/CamView.axaml`, comentário "telas antigas"). Repete a varredura e o desbaste fora do trabalho.
- **L2**: a busca por chamadas de `FacePocket.Build` e `FaceDrilling.Build` em `src/` não acha uso; só `MeshFeaturesTests.cs`.

## Quadro de campos por estratégia

Completa as fichas acima. "Comum" remete aos pontos comuns de cada família.

| # | Parâmetros próprios | Entrada e saída da ferramenta | Colisões no cálculo | Saída |
|---|---|---|---|---|
| F4, F5, F6 | Passo lateral %, sobremetal, entrada, raio de entrada do acabamento | Rampa, hélice, mergulho ou pré-furo; F5 e F6 exigem escolher | Parede e ilhas (contorno) | Movimentos |
| F7 | Os do bolsão mais as ilhas | Igual ao bolsão | Parede e ilhas | Movimentos |
| F8 | Os do bolsão; o lado aberto é achado na peça 3D | Pode entrar por fora | Paredes de verdade | Movimentos |
| F9 | Carga, raio mínimo, dois sentidos, sobremetal de parede e fundo, hélice | Hélice, pré-furo ou por fora | Parede e ilhas, em grade | Movimentos |
| F10 | Os do F9 mais a espessura mínima do resto | Desce no limpo | Igual ao F9 | Movimentos |
| F11 | Lado, ângulo da ponta, largura, profundidade, raio de entrada | Quarto de círculo | Nenhuma além do lado | Um passe |
| F12, F13 | Ciclo, bicada, espera, plano R, ponta, saída | Vertical | Nenhuma | Ciclo fixo |
| F14 | Os do F12, com grupo de furos do 3D | Vertical | Nenhuma | Ciclo fixo |
| F15 | Passo lateral, tolerância, sobra na parede e no fundo, limite e folga | Vertical em avanço | Ponta contra a malha (sem haste) | Movimentos |
| F16 | Os do F15 mais ângulo da rampa | Por fora, rampa ou a prumo com aviso | Ponta contra a malha, também entre pontos | Movimentos |
| F17 | Passo lateral da passada | Junto do desbaste | Ponta contra a malha, também entre pontos | Movimentos |
| F18 | Passo lateral, tolerância, limite ou faces | Vertical, linha a linha | Ponta contra a malha **só nos pontos** | Movimentos |
| F19 | Descida máxima, distância em planta, tolerância, limite | Por volta | Ponta contra a malha | Movimentos |
| F20 | Operação de origem e fresa | Conforme o percurso 3D | Ponta contra a malha | Movimentos |
| R1, R2 | Eixo, ângulos, distância do eixo à face, deslocamentos | Sobe, gira, desce | Só altura do giro (A5) | Movimentos com A, B ou C |
| R3 | Texto, altura, Ø, ângulo inicial, profundidade, passe, avanço na superfície | Vertical em cada traço | Curso do eixo | XYZ com A ou B |
| T1, T2 | Ver ficha T1 | Prolongamento reto no começo e no fim (opcional) | Perfil e ângulo da pastilha | Ciclo |
| T3 | Ø do bruto, faces, profundidade, avanço, Ø interno | Rápido fora da barra; alivia 0,5 mm antes de voltar | Ponto seguro | Movimentos |
| T4 | Face, fundo, bicada, avanço | Pelo centro; volta à frente da face a cada bicada | Ponto seguro | Movimentos |
| T5 | Ø, passo, início e fim em Z, altura, 1º passe, passe mínimo, acabamento | Reta: 2 passos antes, 1 depois | Só furo pequeno demais | Ciclo |
| T6 | Ø da superfície e do fundo, largura, mergulho, recuo, sobremetal | Radial | Largura do bedame contra o canal | Movimentos |
| T7 | Ø externo e interno, fundo, largura, mergulho, avanço reduzido, faixa de Ø do bedame | Em Z | Faixa de Ø do bedame | Movimentos |
| T8 | Z do corte, Ø inicial e final, largura, mergulho, avanço reduzido | Radial | Ponto seguro | Movimentos |

## Comparação com o mercado

Régua: **Temos** = o usuário faz o caso normal hoje. **Em parte** = faz alguns casos. **Falta** = não há cálculo para isso. A lista vem do catálogo do hyperMILL e serve só como conceito; não medimos o produto deles.

### 2.5D

| Estratégia | Situação | Evidência no código | O que falta para completar |
|---|---|---|---|
| Fresamento de bolsões | **Temos** | `src/CncStudio.Core/Cam/Operations.cs:484`; `src/CncStudio.Core/Cam/PocketOptions.cs:26-45` (5 estratégias); `src/CncStudio.Core/Cam/Adaptive.cs:41` | Corrigir A1 e A2. Acabamento de parede em vários Z. Ilhas com altura própria. |
| Bolsões retangulares e inclinados | **Em parte** | Retangular: o bolsão comum atende. Inclinado: só com a face virada (`src/CncStudio.Core/Cam/RotaryIndexing.cs:28,112`) | Bolsão com fundo ou parede inclinada em 3 eixos. Ler o plano inclinado do 3D em vez de digitar o ângulo e a distância. |
| Contorno | **Temos** | `src/CncStudio.Core/Cam/Operations.cs:173-399` | Corrigir A1 e A2. Contorno aberto. Vários passes laterais. Conferir a entrada contra a peça. |
| Contorno em modelo 3D | **Em parte** | Parede, face ou aresta do 3D vira contorno: `src/CncStudio.Core/Cam3D/WallSection.cs:22`, `src/CncStudio.Core/Cam/JobFromGeometry.cs:20-34` | O percurso fica em Z constante e não é conferido contra o resto do modelo no cálculo. Falta desviar da peça e ajustar altura por trecho. |
| Contorno inclinado | **Falta** | Só há aproximações: chanfro em V (`src/CncStudio.Core/Cam/Operations.cs:254`) e contorno pela base em degraus (`src/CncStudio.Core/Cam3D/WallSection.cs:8-13,75`) | Parede com ângulo de saída em passes que mudam o deslocamento com o Z, e contorno com Z variável. |
| Usinagem de restos | **Em parte** | `src/CncStudio.Core/Cam/Adaptive.cs:192-263,736`; `src/CncStudio.Core/Cam/CamStockTimeline.cs:276` usa o bruto simulado | Só com o motor adaptativo e bruto em mapa de alturas. Falta resto de contorno (só cantos) e resto em face girada ou bruto STEP. |
| Fresamento frontal (facear) | **Temos** | `src/CncStudio.Core/Cam/Operations.cs:113` | Só retângulo e só em X. Falta seguir o contorno real, escolher ângulo e corte num sentido só. |
| Fresamento de mergulho | **Falta** | Mergulho existe só como **entrada** do bolsão (`src/CncStudio.Core/Cam/PocketOptions.cs:7-23`) | Desbaste em mergulhos sucessivos, com passo lateral, passo à frente e recuo inclinado. |
| Indexação multieixos | **Em parte** | 4º eixo: `src/CncStudio.Core/Cam/RotaryIndexing.cs:112`; 3+2: `:28` | Corrigir A5. Cabeçote e misto. Plano lido do 3D. G68.2 / CYCLE800. Prova em máquina. |

Contagem 2.5D: 3 temos, 4 em parte, 2 falta.

### 3D

| Estratégia | Situação | Evidência no código | O que falta para completar |
|---|---|---|---|
| Desbaste de estoque arbitrário | **Em parte** | Bloco, cilindro e tubo só delimitam a área: `src/CncStudio.Core/Cam/Surface3D.cs:181-191`. Bruto STEP é ignorado (`:183`) | Bruto em STEP/STL (fundido, forjado) e material deixado por operação anterior no desbaste comum. |
| Desbaste otimizado em 3D | **Em parte** | Voltas no contorno, com rampa: `src/CncStudio.Core/Cam3D/SurfaceRoughLoops.cs`, `LoopPath.cs` | Carga constante em 3D (o adaptativo é só 2D). Níveis nas faces planas. Avanço conforme o material. |
| Acabamento completo | **Em parte** | Varredura e nível Z existem separados; o nível Z põe voltas extras nas partes rasas (`src/CncStudio.Core/Cam3D/SurfaceZLevels.cs`) | Uma operação que separe íngreme e raso pelo ângulo e use a melhor em cada área, cobrindo plano e parede. |
| Acabamento equidistante | **Falta** | O "passo lateral máximo" do nível Z é medido em planta, não sobre a superfície (`src/CncStudio.Core/Cam/Surface3D.cs:44-45`) | Passadas com distância constante medida na superfície. |
| Acabamento em nível Z | **Em parte** | `src/CncStudio.Core/Cam3D/SurfaceZLevels.cs:84`; testes `CamNivelZ01Tests` | Cortar parede em pé (hoje não corta, `:110`), fresa toroidal e de topo, ligação em rampa ou hélice entre níveis. |
| Acabamento de forma em nível Z | **Falta** | Busca por estratégia desse tipo em `src/CncStudio.Core/Cam3D` não achou nada | Reconhecer planos e superfícies regradas íngremes e acabar com fresa que não seja esférica. |
| Fresamento de caminho livre | **Falta** | Contorno precisa ser fechado (`src/CncStudio.Core/Cam/Operations.cs:293`); cadeia aberta do DXF é só contada (`src/CncStudio.App/Modules/JobView.axaml.cs:486`) | Seguir curva aberta em 2D e 3D, com ou sem projeção na superfície. |
| Usinagem de fluxo de curva | **Falta** | A peça vira malha na leitura (`src/CncStudio.Step/StepMeshReader.cs:53-70`): não há linhas da superfície para seguir | Guardar a superfície do CAD (B-Rep) ou curvas guia. É mudança de base. |
| Nervuras e ranhuras | **Falta** | Ranhura é "em breve" (`src/CncStudio.Core/Cam/CamPalette.cs:74`). Fora do CAM há um rasgo reto simples (`src/CncStudio.Core/Generators/SlotGenerator.cs`) | Reconhecer a ranhura, desbastar com fresa fina em rampa ou trocoidal, acabar paredes e fundo. |
| Restos automático | **Em parte** | Mede a sobra, prevê cada fresa e cria as operações: `src/CncStudio.Core/Cam/Surface3D.cs:337,460`; `src/CncStudio.Core/Cam3D/SurfaceRest.cs:185` | Escolher a sequência de fresas sozinho, separar raso e íngreme, valer em face girada. |

Contagem 3D: 0 temos, 5 em parte, 5 falta.

**Leitura direta.** O 2.5D está perto do uso normal, mas precisa primeiro das correções A1 e A2, que geram corte errado em desenho comum. O 3D cobre desbaste e dois acabamentos com fresa esférica. O maior limite de base é trabalhar só com malha: sem a superfície do CAD, fluxo de curva e forma em nível Z não têm de onde sair.

### Ideias para o TO-BE (não são decisão)
1. Corrigir A1, A2, A3 e A4 antes de qualquer estratégia nova.
2. Conferência única contra gouge, em todo movimento e não só nos pontos, para 2D e 3D.
3. Contorno aberto e vários passes laterais: reaproveitam o motor de deslocamento.
4. Acabamento completo juntando varredura e nível Z, que já existem.
5. Guardar a superfície do STEP junto da malha.

## Questões pendentes
- O arco de entrada do chanfro (F11) usa a mesma rotina do A2, mas não foi rodado.
- Os achados A estão em arquivo próprio do bloco CAM; C2 veio do bloco Assist e foi só citado.
- A tela não foi operada nesta auditoria: a chegada ao usuário foi provada pela leitura do código. Os testes da tela (`App.trx`) abortaram por falta de servidor gráfico; ver [testes](10-testes-desempenho.md).
- Nenhuma estratégia tem prova em máquina real.
