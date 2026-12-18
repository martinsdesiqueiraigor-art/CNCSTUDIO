# Ficha CODE-4EIXO-01: botão do 4º eixo e 3D certo ao reabrir o programa salvo (P)

Base: `origin/dev` 703f369. Pedido do Igor em 18/12 (programa do CAM web com B90/B180: o botão "De frente para o eixo rotativo" aparece logo depois de gerar e some ao reabrir o arquivo salvo). Ele escolheu no cartão: **linha no programa + detecção**.

## Causa
O Code web só recebe o giro da mesa (`RotaryPartFrame`) do formulário do CAM, na hora de gerar (`MainView.Cam.cs`, `_pendingCamFrame`). `LoadProgram` apaga a informação ao abrir qualquer arquivo. Sem ela, o botão some (`HasRotatedPart`) e o 3D corta as faces B90 e B180 em cima da peça.

## Escopo
- **S1** Core `Scene/RotaryProgramHeader`: escreve e lê a linha `(4O EIXO B NA MESA CENTRO X0 Z0 [INVERTIDO])` (A: centro em Y e Z); `Supposed` = A/B girados sem linha → centro no zero da peça; `SupposedWarning` = aviso na linha que gira a mesa.
- **S2** `CamQuickJson` (CAM web, face girada e texto no cilindro) põe a linha logo depois de "GERADO PELO CASILLAS CAM". `CamPost` não muda: os 8 G-codes de referência ficam iguais.
- **S3** Code web `Analyze`: giro do CAM recém-gerado; senão, a linha do programa; senão, se A/B giram, centro suposto no zero da peça + aviso na lista de avisos.
- Testes novos `Code4Eixo01Tests`. Nenhum teste existente muda. .exe fica como está (usa o perfil da máquina).

## Como trabalhar
Regras de fluxo do CLAUDE.md (seção "Como trabalhar").
