# TESTE-F1-01 — Volta (peça-teste de fresa CASILLAS-F1)

Ficha G aprovada pelo Igor (28/11, 23:10; corte para 4 testes 29/11, 00:22). Fatia a autorizada (29/11, "fatia a da TESTE-F1-01, pode"). Nenhum código de `src/` mudou.

## Fatia a: peça e CAM
- **Arquivos** em `tests/pecas-teste/F1/`: script `F1.solidcraft.json`, `F1.step`, `F1.stl`, prints iso e topo (do PC do Igor, SolidCraft 0.51.2), banco `F1.casillas-ferramentas` (T1 topo Ø16, T2 topo Ø6, T3 broca Ø9 118°, T4 broca Ø6,8, T5 centro Ø6 90°, T6 esférica Ø6, T7 broca Ø6), e os trabalhos com o programa Fanuc de referência:
  - `F1.casillas-job` + `F1.nc` (O1001, 13 operações, 8916 linhas): facear topo a partir do material; contorno por fora em dois níveis; bolsão adaptativo T1 pela face Z−12 (laços Automático: ilha Ø16, furo Ø20 ignorado); furo Ø20 por bolsão com hélice; bolsão aberto; desbaste 3D da calota com topo; resto T2 no bolsão; canal 8 mm por dentro; acabamento 3D com esférica; chanfro do Ø20; furos pelo reconhecimento (4 × Ø9 passantes com ponta passa, G83; 2 × Ø6,8 cegos de 15, G83).
  - `F1-lateral.casillas-job` + `F1-lateral.nc` + `F1-lateral.maquina.json` (O1002, 4º eixo B na mesa): 2 furos Ø6 na face X+ em B90, depois o chanfro 1 × 45° do contorno de cima, com o B voltando a 0° antes dele.
- **Montagem** (`PecasTeste/F1Part.cs`): pela rota da tela onde existe no Core: bolsões por `CamJobFromGeometry.Add` na face do fundo (Automático); furação por `HoleRecognizer` + `CamJobPart.AddDrilling`; ferramentas por `ToolBankPick.Apply`; o resto em código. Peça STEP com "topo em Z0" desligado (o modelo já vem com topo em Z0 e centro em X0 Y0); zero "Origem do desenho", Z0 no topo. Regravar a referência: `F1_REGRAVAR=1` (só depois de mudança intencional conferida).
- **Por que dois trabalhos:** a face girada passa o bruto por operação do trabalho inteiro para voxel, e no voxel o desbaste de resto e o "começar no material" não valem (achado 1).

## Teste (1, com 2 casos)
`F1Tests.Trabalho_F1_gera_igual_a_referencia_sem_rapido_no_material_nem_gouge` (`F1`, `F1-lateral`): o trabalho montado é igual ao arquivo salvo; o arquivo aberto gera, linha a linha, o `.nc` de referência; nenhum rápido anda e muda Z junto nem anda abaixo do topo da operação (antes do giro); nenhum rápido no material operação por operação; peça × bruto no fim sem gouge (só no `F1`; o lateral é voxel). Core **2301 verdes** (2299 + 2 casos), 8 G-codes intactos. Nenhum teste existente mudou. ≈9 s o caso `F1`.

## Achados (nenhum corrigido aqui; cada um pede ficha própria)
1. **Face girada desliga resto e "começar no material" do trabalho inteiro.** Uma só operação 3+2 põe todo o bruto por operação em voxel (`CamStockTimeline.NeedsVoxels`); o resto dá erro e o topo do material volta ao digitado. Num CAM de mercado a peça F1 sai num trabalho só. Aqui precisou de dois.
2. **Bolsão aberto em um lado = "limite misto".** O bolsão 20 × 15 que sai pela borda (3 paredes, 1 lado aberto) pelo 3D, laços Automático, dá `MixedBorderError`. Feito como bolsão fechado até Y50 (o trecho fora da peça é ar), com rampa; sem "entrada pelo lado".
3. **Furação reconhecida lista o rebaixo da calota como furo Ø40** (topo 0, fundo −10, cego). É um rebaixo circular com a calota dentro; virar Furação seria errado. Ficou fora da furação.
4. **Topo do desbaste 3D em Z0 recusado**: o STL tem Z máx. 2,8 × 10⁻¹⁴ e o Core exige topo ≥ ponto mais alto, sem tolerância. Usado topo Z2 (o bruto).
5. **Operações 3D sem limite de área**: desbaste e acabamento passam pela peça inteira (o acabamento esférico da calota varre os 120 × 90). O Fusion tem "Machining boundary". Aumenta o programa (3600 linhas só no acabamento, passo 1,5).
6. **Canal por dentro desce na vertical** (aviso do próprio Core). Sem rampa no contorno por dentro.

Programação (não é defeito do produto): o chanfro do Ø20 com centro Ø10 e ponta 2 mm abaixo tocava a parede do bolsão (borda do furo a 2 mm dela); a peça × bruto acusou 142 mm³ de gouge. Ficou T5 Ø6 e ponta 3 mm abaixo.

## O que o Igor confere no .exe (passo 2 do "Pronto quando")
1. CAM → abrir `tests/pecas-teste/F1/F1.casillas-job` (peça `F1.step` na mesma pasta; banco `F1.casillas-ferramentas` ativo).
2. Código NC: igual ao `F1.nc` (Copiar e comparar).
3. Repetir com `F1-lateral.casillas-job` e a máquina `F1-lateral.maquina.json`: igual ao `F1-lateral.nc`. Conferir na simulação que o furo sai na face X+ (sentido do B não verificado).

## Limites
- Nada em máquina. Sentido do giro B e pivô (Z−25 em X0) escolhidos para o teste, não medidos.
- O bruto do lateral é a caixa da peça (aproxima o estado depois do F1; os bolsões não entram).
- Fatias b (edição, 2 testes), c (Code, 1 teste) e d (roteiro) ainda não feitas.
