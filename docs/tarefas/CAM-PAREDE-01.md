# Ficha CAM-PAREDE-01: volta na parede do desbaste adaptativo
Tamanho: G · Base: origin/dev em 3da2b85 · Ramo: ajuste-CAM-PAREDE-01
Objetivo: o desbaste adaptativo não deixa casca na parede sem avisar, e faz a volta quando o canto tem o raio da fresa.
Pode mexer: `src/CncStudio.Core/Cam/Adaptive.cs`, `StepCorners.cs` (passa a servir ao Assist e ao CAM), testes do adaptativo e da F1.
Não pode mexer: telas, formato de arquivo, pós e bolsão em anéis.
Testes autorizados a mudar: regravar `tests/pecas-teste/F1/F1.nc` e ajustar os testes da F1 que conferem esse programa. Só o resto do bolsão deve mudar. Os 8 G-codes de referência não mudam. Se outro teste precisar mudar, parar e perguntar.

Fatias:
- S1: se a volta na parede ou na ilha não sai, a operação avisa com o motivo.
- S2: canto com o raio da fresa vira arco com 0,01 mm a mais, só para calcular a volta (0,004 mm de diferença no canto).
- S3: regravar a F1, simular e comparar a parede com o modelo.

Pronto quando:
1. A simulação da F1 depois do resto do bolsão não mostra casca na parede.
2. Bolsão com fresa maior que o canto mostra o aviso.
3. Bolsão que já fazia a volta gera o mesmo G-code de antes.

Decisões já tomadas (Igor, 22/12): ficha aprovada, com a regravação do F1.nc.

Fora desta ficha: acabamento de parede como operação própria.

Como trabalhar: regras do CLAUDE.md. PR em rascunho para o `dev`, sem merge, sem tag e sem workflow à mão.
