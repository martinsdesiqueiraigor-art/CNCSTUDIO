# CAM-SIEMENS-D1: corretor D1 na fresa Siemens

Aprovada pelo Igor em 22/12, com autorização para mudar 1 linha em `fresa-bloco-siemens.nc`, 1 linha em `fresa-texto-cilindro.nc` e 1 linha em `CamPostTests.cs`. Tamanho P.

Na fresa Siemens o CAM escrevia o D igual ao T (`CamPost.cs`). Passa a sair sempre `D1`. Fanuc, torno e simulação não mudam.
