# Ficha CAM-DESBASTE-VOLTAS-01: desbaste 3D em voltas no contorno
Tamanho: G · Aprovada pelo Igor em 25/12 ("Aprovado as duas fichas"; início: "Agora", depois da CAM-NIVELZ-01)
Base: ramo ajuste-CAM-NIVELZ-01 (PR 385; mexe nos mesmos arquivos) · Ramo: ajuste-CAM-DESBASTE-VOLTAS-01
Objetivo: no Desbaste 3D da fresa, escolher entre as linhas em X de hoje e voltas que acompanham a peça em cada nível.
Página com as imagens de referência: https://claude.ai/artifact/VYMiRQnaEidJbmFAAk6GCX
Pode mexer: no Core, um arquivo novo para o percurso, `SurfaceRoughing`, `SurfaceRest` (só para separar o que é comum), `Surface3D`, `Surface3DMemory`, `CamJobInfo`, `CamJobJson`, `CamWarnings`; no App, `JobView.Props`.
Não pode mexer: acabamento 3D, os programas do "Usinar resto", bolsões, torno, Assist, Code.
Testes autorizados a mudar: nenhum. Programas de referência: nenhum previsto para mudar.

## O que muda
- **Percurso** (aba Estratégia do Desbaste 3D): "Linhas em X" (padrão) ou "Voltas no contorno".
- **Ângulo da rampa**: só nas voltas; nasce vazio, e vazio deixa a operação Incompleta.
- O percurso só vai para o arquivo quando é o novo.

## Percurso
- Voltas paralelas à peça com a sobra, no passo lateral. Termina um nível antes do próximo.
- Lado aberto: entra por fora do bruto, de fora para a peça.
- Área fechada: entra em rampa ao longo da volta, até o ângulo digitado, e abre de dentro para a parede. Volta curta demais entra a prumo e avisa.
- De uma volta para outra passa pelo material, em avanço de corte. Concordante. Não fica núcleo em pé.

## Fatias
1. Percurso. 2. Operação no trabalho e testes. 3. Tela. 4. Conferência e relatório.

## Pronto quando
1. F2, desbaste da calota: menos descidas e tempo igual ou menor que em linhas.
2. Sem corte na peça e sem G00 no material.
3. Sobra não maior que em linhas, sem núcleo em pé.
4. Lado aberto entra por fora do bruto.
5. Apagar o ângulo deixa a operação Incompleta e trava o Gerar.
6. Voltar para Linhas em X dá o mesmo programa; salvar e reabrir também.

Para depois: pular material já cortado por operações de cima; adaptativo 3D; terminar uma região antes de outra.
Mudança do Igor em 26/12: "Conferir somente na F2" (a ficha previa também a op. 7 da F1).
