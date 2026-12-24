# Ficha CAM-RESTO3D-01: Usinar resto
Tamanho: G · Situação: aguarda a aprovação do Igor (não começar antes)
Base: origin/dev em c568cf0 (com os PRs 375 e 376) · Ramo: ajuste-CAM-RESTO3D-01
Objetivo: clicar em "Usinar resto", marcar fresas menores do armário, e o CAM cria operações que cortam só a sobra das operações 3D.
Página com as imagens de referência: https://claude.ai/artifact/5KNiDKdCPwg598pfh6ywkW
Ler: `CamLeftover.cs`, `CamStockTimeline.cs` (`RestInMaterial`), `SurfaceCutters.cs`.
Pode mexer: no Core, um arquivo novo para previsão e percurso do resto 3D, `Surface3D`, `CamStockTimeline`, `RestStock`, `CamJob`, `CamJobInfo`, `CamJobJson`, `CamLeftover`, `CamPalette`, `CamWarnings` e `CamJobValidation`; no App, `JobView` e `AvisosConsole`.
Não pode mexer: torno, Assist, Code, bolsões ("Desbaste de resto" 2D fica igual).
Testes autorizados a mudar: nenhum. Programas de referência: nenhum previsto para mudar.

## O que muda
- **Botão:** na linha da sobra no Validar e no menu da operação 3D na árvore. Só para sobra de desbaste ou acabamento 3D.
- **Painel:** sobra atual; fresas ativas do armário (topo, toroidal, esférica) com a sobra prevista de cada uma; "Ignorar resto mais fino que" digitado (vazio não cria); previsão somada das marcadas. Cálculo fora da tela, podendo cancelar.
- **Nenhuma resolve:** avisa e diz até que Ø uma fresa de topo limparia o canto. Só informa; nunca cria ferramenta.
- **Criar:** uma operação por fresa, da maior para a menor, no grupo "Resto da op. N", depois da última operação que corta na área. Passo lateral e passe em Z vazios, ou com os valores iniciais do usuário. F do armário; T é só a posição.
- **Cálculo em ordem:** o resto usa o bruto das operações de cima (como o desbaste de resto 2D) e recalcula quando elas mudam. Sem bruto por operação, voxel, face girada ou forma de ferramenta desconhecida: não gera e diz o motivo.

## Percurso
- Em cada passe em Z, a máscara é onde a fresa, na altura em que encosta na peça (`SurfaceCutters`), tira mais que o resto mínimo da sobra da operação de origem.
- Voltas paralelas à borda da máscara, com o passo lateral. Altura conferida também entre pontos, para não invadir a peça.
- Posição em que a fresa pegaria material alto fora da área da sobra fica de fora.
- Entrada em rampa ao longo da volta, com a descida limitada ao avanço em Z. Sem rampa possível, avisa.
- Junto da parede a volta precisa encostar de verdade: o rascunho parava 0,12 mm antes, e isso é a provável causa dos 39 mm³ na F1.

## Medido (simulação, rascunho fora do produto, célula 0,31 mm)
- F2, sobra 168,1 mm³, até 3 mm. Melhor resultado possível por fresa: topo Ø16 168,1; Ø6 165,5; Ø5 116,8; Ø4 29,1; Ø3 0,3. Esférica Ø6 136,2; Ø4 55,5; Ø3 26,0; Ø2 7,3.
- F2, percurso de rascunho, Topo Ø3, passo 1 e passe em Z 1: 0,9 mm³, 510 mm de corte, 10 descidas. No CAM: "sem sobra". Ø4 e depois Ø3: 36,5 e 0,2 mm³.
- F1, Topo Ø3, passo 1 e passe em Z 1,5: de 552 para 39 mm³ (melhor possível: cerca de 5).
- O rascunho descia a prumo; a rampa ainda não foi testada.

## Fatias
1. Previsão por ferramenta e percurso, com testes na F1 e na F2 e G-code Fanuc e Siemens.
2. Operação de resto no trabalho: ordem, recálculo, sobra, salvar e abrir.
3. Painel e botão. Junto: a mensagem "operação criada" deixa de aparecer com a marca "Erro".
4. Teste no Windows com F1 e F2, fotos e relatório.

Ferramenta de teste: Topo Ø3 "a conferir" em `tests/pecas-teste/F2/F2.casillas-ferramentas` (novo, com as da F1). O armário do Igor não é alterado.

## Pronto quando (Windows)
1. F2: "Usinar resto" mostra a sobra atual e a previsão de cada fresa.
2. Marcar a Topo Ø3 cria uma operação em "Resto da op. 3", com os campos vazios pendentes.
3. Preenchida, a sobra da calota fica abaixo de 2 mm³, sem corte além da peça nem rápido no material.
4. Duas fresas marcadas criam duas operações; a segunda corta só o que a primeira deixou.
5. Mudar o acabamento da calota recalcula o resto.
6. Salvar e abrir de novo gera o mesmo programa.

## Como trabalhar
- Seguir da fatia 1 à 4 sem parar. Voltar ao Igor só no fim, para o merge, ou se a ficha precisar mudar.
- Durante a fatia: compilar só o projeto mexido e rodar só a classe de teste da área. A suíte do Core, com o teste mestre (8 G-codes), uma vez antes do PR.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada um.
- Um commit por fatia, com o nome dela no título, e push a cada fatia.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Volta em `docs/tarefas/CAM-RESTO3D-01-volta.md`.
