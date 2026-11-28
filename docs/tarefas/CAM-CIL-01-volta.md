# CAM-CIL-01 — Volta (Code desktop simula o bruto redondo como redondo)

Ficha P (Igor, 28/11: "podemos continuar, depois testo").

## Causa
O desktop já monta o setup da simulação pelo comentário `(BRUTO D120 X 28)` (`SetupBinding.ProgramFirst`, DESK-01), e o bruto redondo fica no setup. Mas o `GraphicsPanel` criava a grade só pelo bloco que envolve o bruto (`MillStock`) e nunca aplicava a forma. A web aplica a forma pela fábrica (`SimulationFactory.Create`). Por isso o Code desktop desenhava o Ø120 do BOLTED_FLANGE como bloco 120 × 120.

## O que mudou
- Core `SimulationFactory.MillShapeOf` (novo): bruto do setup com forma na fresa (redondo, tubo ou sextavado em pé e válido). Null para prisma, bruto deitado (voxels) ou inválido.
- App `GraphicsPanel`: depois de criar a grade, aplica a forma (`ApplyRoundShape`) quando `MillShapeOf` diz que há. As células fora do círculo (e no furo do tubo) ficam sem material desde o início, como na web.
- Core `SimulationFactory.Create` sem bruto no setup (o 3D do CAM simula sem setup): lê a forma do comentário pelo `ProgramStock`, como a web. Antes ficava com o bruto automático em volta do corte.
- Nada muda no G-code, no arquivo nem nos motores de simulação. A web não muda.

## Testes
- Novo `CamCil01Tests` (3): o desktop, montado como o `GraphicsPanel`, tem o canto do bloco sem material e o centro com material; a fábrica sem setup lê a forma do comentário; prisma, bruto deitado e sem setup não têm forma.
- Nenhum teste existente mudou. Core: **2267 verdes**, 8 G-codes intactos. App compila sem avisos.

## O que o Igor confere no .exe
1. Enviar o BOLTED_FLANGE ao Code: o bruto aparece redondo (Ø120), sem os cantos do bloco.
2. Um programa com bruto prisma continua igual.

## Limites
- O 3D do Code não foi visto neste ambiente (o 3D não desenha no Xvfb). A grade foi conferida pelos testes.
