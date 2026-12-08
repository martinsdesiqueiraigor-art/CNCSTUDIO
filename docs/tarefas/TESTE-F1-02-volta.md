# TESTE-F1-02 — Volta (furos laterais da F1 na face X+)

Ficha P aprovada pelo Igor (29/11, 04:17). Base `9dd3aef`. Nada em `src/`.

## Achado 11 da F1: não era defeito
O Code gira o B: recalculado com o perfil "F1: 4o eixo B na mesa" (`RotaryPartFrame.ToPart`), o `F1-lateral.nc` antigo furava a face **X−** (X−60 a X−48, Y ±20, Z−25). Com o B na mesa, B+90° deixa a X− para cima; CAM e Code usam a mesma conta. A TESTE-F1-01 montou B90 achando que era a X+, e o teste no .exe olhou a face errada.

## O que mudou
- `F1Part.SideJob`: face `B−90` (antes `B90`). Regravados `F1-lateral.casillas-job` e `F1-lateral.nc` (só a linha `G0 B-90.`; autorizado na ficha).
- `F1Tests` (caso lateral): no fim do bruto por operação (voxel), o furo Ø6 em X55, Y ±20, Z−25 está vazio e o mesmo ponto em X−55 tem material. Com o B90 antigo o teste falharia.
- `docs/testes/F1-roteiro.md`: passo D com B−90 e o lado esperado no Code.

## Testes
Core **2311 verdes**; 8 G-codes intactos; `F1.nc` intacto.

## O que o Igor confere no .exe
1. `F1-lateral` (perfil B na mesa): Código NC igual ao `F1-lateral.nc` novo.
2. Enviar ao Code: os 2 furos na face X+.
