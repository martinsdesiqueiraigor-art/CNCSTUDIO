# Ficha CAM-NIVELZ-01: acabamento 3D em nível Z
Tamanho: G · Aprovada pelo Igor em 25/12 ("Aprovado as duas fichas"; início: "Agora")
Base: origin/dev em 9032a85 · Ramo: ajuste-CAM-NIVELZ-01
Objetivo: no Acabamento 3D da fresa, escolher entre a varredura em X de hoje e voltas em altura fixa.
Página com as imagens de referência: https://claude.ai/artifact/Y1Ztzs5fGs7nfrhLZaSaB7
Pode mexer: no Core, um arquivo novo para o percurso, `SurfaceFinish`, `Surface3D`, `Surface3DMemory`, `CamJobInfo`, `CamJobJson`, `CamWarnings`; no App, `JobView.Props`.
Não pode mexer: desbaste 3D, "Usinar resto", bolsões, torno, Assist, Code.
Testes autorizados a mudar: nenhum. Programas de referência: nenhum previsto para mudar.

## O que muda
- **Estratégia** (aba Estratégia do Acabamento 3D): "Varredura em X" (padrão) ou "Nível Z".
- **Passo em Z** e **Passo lateral máximo**: nascem vazios; vazio deixa a operação Incompleta.
- "Onde cortar" e Tolerância 3D iguais. A estratégia só vai para o arquivo quando é a nova.

## Percurso
- De cima para baixo; áreas separadas terminam uma de cada vez.
- Volta extra só onde a parte rasa pede, até o passo lateral máximo.
- De uma volta para outra a ferramenta segue a superfície, em avanço; sobe se for sair da área escolhida.
- Concordante nas voltas fechadas; pedaço aberto pode alternar.
- Área plana não é cortada: avisa e indica a Varredura em X. Parede em pé continua no Contorno.

## Fatias
1. Percurso e testes, com G-code Fanuc e Siemens. 2. Operação no trabalho. 3. Tela. 4. Conferência e relatório.

## Pronto quando
1. Calota, esférica Ø6, 0,5 e 0,5, tolerância 0,01: uma descida e até 70 s de corte.
2. Validar sem corte na peça e sem G00 no material.
3. Sobra na calota até 10 mm³; degrau no topo até 0,05 mm.
4. Apagar um dos passos deixa a operação Incompleta e trava o Gerar.
5. Voltar para Varredura em X dá o mesmo programa de antes.
6. Salvar e reabrir dá o mesmo programa.
7. F2: chanfro de fora em nível Z sem entrar nas faces vizinhas.

Mudança do Igor em 26/12: "Conferir somente na F2".
