# TESTE-F1-01 — Volta (peça-teste de fresa CASILLAS-F1)

Ficha G aprovada pelo Igor (28/11, 23:10; corte para 4 testes 29/11, 00:22). Fatia a autorizada (29/11, "fatia a da TESTE-F1-01, pode"). Nenhum código de `src/` mudou.

## Fatia a: peça e CAM
- **Arquivos** em `tests/pecas-teste/F1/`: script `F1.solidcraft.json`, `F1.step`, `F1.stl`, prints iso e topo (do PC do Igor, SolidCraft 0.51.2), banco `F1.casillas-ferramentas` (T1 topo Ø16, T2 topo Ø6, T3 broca Ø9 118°, T4 broca Ø6,8, T5 centro Ø6 90°, T6 esférica Ø6, T7 broca Ø6), e os trabalhos com o programa Fanuc de referência:
  - `F1.casillas-job` + `F1.nc` (O1001, 13 operações, 8916 linhas): facear topo a partir do material; contorno por fora em dois níveis; bolsão adaptativo T1 pela face Z−12 (laços Automático: ilha Ø16, furo Ø20 ignorado); furo Ø20 por bolsão com hélice; bolsão aberto; desbaste 3D da calota com topo; resto T2 no bolsão; canal 8 mm por dentro; acabamento 3D com esférica; chanfro do Ø20; furos pelo reconhecimento (4 × Ø9 passantes com ponta passa, G83; 2 × Ø6,8 cegos de 15, G83).
  - `F1-lateral.casillas-job` + `F1-lateral.nc` + `F1-lateral.maquina.json` (O1002, 4º eixo B na mesa): 2 furos Ø6 na face X+ em B90, depois o chanfro 1 × 45° do contorno de cima, com o B voltando a 0° antes dele.
- **Montagem** (`PecasTeste/F1Part.cs`): pela rota da tela onde existe no Core: bolsões por `CamJobFromGeometry.Add` na face do fundo (Automático); furação por `HoleRecognizer` + `CamJobPart.AddDrilling`; ferramentas por `ToolBankPick.Apply`; o resto em código. Peça STEP com "topo em Z0" desligado (o modelo já vem com topo em Z0 e centro em X0 Y0); zero "Origem do desenho", Z0 no topo. Regravar a referência: `F1_REGRAVAR=1` (só depois de mudança intencional conferida).
- **Por que dois trabalhos:** a face girada passa o bruto por operação do trabalho inteiro para voxel, e no voxel o desbaste de resto e o "começar no material" não valem (achado 1).

## Teste da fatia a (1, com 2 casos)
`F1Tests.Trabalho_F1_gera_igual_a_referencia_sem_rapido_no_material_nem_gouge` (`F1`, `F1-lateral`): o trabalho montado é igual ao arquivo salvo; o arquivo aberto gera, linha a linha, o `.nc` de referência; nenhum rápido anda e muda Z junto nem anda abaixo do topo da operação (antes do giro); nenhum rápido no material operação por operação; peça × bruto no fim sem gouge (só no `F1`; o lateral é voxel). Core **2301 verdes** (2299 + 2 casos), 8 G-codes intactos. Nenhum teste existente mudou. ≈9 s o caso `F1`.

## Fatia b: edição (2 testes, `PecasTeste/F1EditTests.cs`)
Autorizada pelo Igor (29/11, 01:00, "Concordo" ao plano: seguir com b e c).
- `Trocar_o_diametro_da_T2_refaz_as_3_operacoes_dela_e_so_elas`: como a tela (Ø mudado numa operação vale para todo o T, `ApplyToolGeometry`), T2 Ø6 → Ø5 no trabalho e no banco: as 3 operações da T2 (bolsão aberto, resto, canal) são refeitas e as outras 10 saem idênticas; o cabeçalho leva `TOPO D5`; sem rápido no material e sem gouge.
- `Apagar_o_bolsao_do_meio_refaz_o_resto_e_acusa_o_rapido_no_furo_D20`: Remover o bolsão adaptativo: o resto refaz (3966 → 4942 movimentos; 9,3 → 11,3 cm³ tirados) e o bruto das seguintes é refeito: o furo Ø20, que vinha depois do bolsão, passa a descer em rápido no material (X−11 Y0 Z−10) e é acusado.
- Observação: o desbaste 3D (área = bruto inteiro, achado 5) já desbasta o bolsão até a sobra; por isso o resto tira só +2 cm³ quando o bolsão some.
- Core **2303 verdes**; 8 G-codes intactos; nenhum teste existente mudou. Os 2 testes levam ≈20 s cada (bruto por operação da peça inteira).

## Fatia c: Code (1 teste, `PecasTeste/F1CodeTests.cs`)
- `Code_abre_o_F1_sem_pacote_e_simula_ate_o_fim_como_o_CAM`: pela rota do desktop sem `.casillas-cam` (`CamHandoffProgram.Read` → `FillStock` → `ApplyDiameters` → perfis do pacote): bruto 124 × 94 × 42 em X−62 Y−47 Z−40; T1–T6 com o mesmo tipo, Ø e ângulo que o pacote levaria (T5 só faz chanfro: vai como fresa em V 90°, regra da OPS-A-02); análise sem erro; simulação até o fim sem rápido no material; volume no fim **igual** ao do bruto por operação do CAM (359 912 mm³, 0,00%; tolerância ±1%).
- Core **2304 verdes**; 8 G-codes intactos; nenhum teste existente mudou.

## Fatia d: roteiro do .exe
- `docs/testes/F1-roteiro.md`: banco e trabalho F1, Código NC × `F1.nc`, Code com o F1, trabalho lateral com o perfil B; o que esperar, onde tirar print e o que hoje é achado conhecido (não falha do PR). Só documento: sem teste novo, suíte não rodada de novo (nada mudou em código).
- Conferido de novo no .exe (01:18): a lista "Máquina" do Code só tem Automático, Fresa e Torno; com o perfil B ativo no CAM, o Code continua simulando o lateral sem girar o B (achado 11).

## Teste no .exe (Claude, PR 236, 29/11, 00:52–00:57)
- **F1:** banco F1 importado e ativo; a peça teve de ser apontada à mão ("Localizar de novo": o trabalho guarda só `F1.step`, sem pasta). 13 operações prontas. Código NC **igual ao `F1.nc` em tudo, menos o acabamento 3D** (op. 10): no .exe a malha vem do STEP (OpenCASCADE), no teste do STL; Z difere em centésimos (8818 × 8917 linhas). Da op. 10 em diante o console mostra "Gouge … 0,0 cm³" como Erro.
- **F1-lateral:** perfil "F1: 4o eixo B na mesa" criado na tela; código **idêntico ao `F1-lateral.nc`**. Enviado ao Code: 0 erros, mas o Code estava em "Máquina: Automático" (sem o B): furou no ar; o lado dos furos não foi conferido.
- O ajuste "trabalho com a peça em STL" não dá sem mexer em `src/`: o Trabalho só aceita STEP (`PickPartStep`, `StepMeshReader`). Vai para a CAM-ACHADOS-02.

## Achados (nenhum corrigido aqui; cada um pede ficha própria)
1. **Face girada desliga resto e "começar no material" do trabalho inteiro.** Uma só operação 3+2 põe todo o bruto por operação em voxel (`CamStockTimeline.NeedsVoxels`); o resto dá erro e o topo do material volta ao digitado. Num CAM de mercado a peça F1 sai num trabalho só. Aqui precisou de dois.
2. **Bolsão aberto em um lado = "limite misto".** O bolsão 20 × 15 que sai pela borda (3 paredes, 1 lado aberto) pelo 3D, laços Automático, dá `MixedBorderError`. Feito como bolsão fechado até Y50 (o trecho fora da peça é ar), com rampa; sem "entrada pelo lado".
3. **Furação reconhecida lista o rebaixo da calota como furo Ø40** (topo 0, fundo −10, cego). É um rebaixo circular com a calota dentro; virar Furação seria errado. Ficou fora da furação.
4. **Topo do desbaste 3D em Z0 recusado**: o STL tem Z máx. 2,8 × 10⁻¹⁴ e o Core exige topo ≥ ponto mais alto, sem tolerância. Usado topo Z2 (o bruto).
5. **Operações 3D sem limite de área**: desbaste e acabamento passam pela peça inteira (o acabamento esférico da calota varre os 120 × 90). O Fusion tem "Machining boundary". Aumenta o programa (3600 linhas só no acabamento, passo 1,5).
6. **Canal por dentro desce na vertical** (aviso do próprio Core). Sem rampa no contorno por dentro.
7. **Caminho da peça sem pasta**: o .exe não acha `F1.step` ao lado do trabalho (só caminho completo).
8. **Acabamento 3D depende da malha** (STEP no .exe, STL no teste): a referência automática não bate com o .exe nessa operação; o Trabalho não aceita STL como peça.
9. **Gouge de 0,0 cm³ vira Erro** no console (comparação com a malha do STEP).
10. **Trocar o perfil de máquina com o trabalho aberto não atualiza** a árvore ("sem perfil") nem o código, até reabrir o trabalho.
11. **Code não gira o B do programa lateral** (fura no ar, acima da peça), mesmo com o perfil B ativo no CAM; o lado dos furos não pôde ser conferido.

Programação (não é defeito do produto): o chanfro do Ø20 com centro Ø10 e ponta 2 mm abaixo tocava a parede do bolsão (borda do furo a 2 mm dela); a peça × bruto acusou 142 mm³ de gouge. Ficou T5 Ø6 e ponta 3 mm abaixo.

## O que o Igor confere no .exe (passo 2 do "Pronto quando")
1. CAM → abrir `tests/pecas-teste/F1/F1.casillas-job` (peça `F1.step` na mesma pasta; banco `F1.casillas-ferramentas` ativo).
2. Código NC: igual ao `F1.nc` (Copiar e comparar).
3. Repetir com `F1-lateral.casillas-job` e a máquina `F1-lateral.maquina.json`: igual ao `F1-lateral.nc`. Conferir na simulação que o furo sai na face X+ (sentido do B não verificado).

## Limites
- Nada em máquina. Sentido do giro B e pivô (Z−25 em X0) escolhidos para o teste, não medidos.
- O bruto do lateral é a caixa da peça (aproxima o estado depois do F1; os bolsões não entram).
- Fatias a–d feitas; a ficha está completa.
