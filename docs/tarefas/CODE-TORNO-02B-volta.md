## CODE-TORNO-02B: relatório
**Feito:** pedido do Igor em 14/12, testando a prévia do dev no celular (sem ficha; escolha no cartão "Tudo: CAM, simulação e desenho").
- Face do inserto na linha de centro: a face de cima (e não mais a aresta abaixo do chanfro) fica no centro da peça; chanfro de cima do inserto de 0,5 para 0,2 mm. A linha ficava 0,5 mm para dentro.
- Zero do bedame no canto do lado da placa (menor Z): o CAM programa canal e sangria por esse canto (Z 3 mm menor com bedame de 3), a simulação corta de Z a Z + largura e o desenho 3D e o 2D do cadastro trazem o inserto e o ponto vermelho nesse canto ("ponta (canto do lado da placa)"). O bedame de face não mudou (zero na aresta de maior Ø).
**Arquivos:** `src/CncStudio.Core/Cam/Lathe.cs` (canal), `LatheParting.cs` (sangria), `LatheJobValidation.cs` (menor Z cortado), `Scene/LatheToolShape.cs`, `Scene/SceneMeshes.cs`, `src/CncStudio.Web/wwwroot/tool-drawing.js`, `tests/pecas-teste/T1/T1.nc`, `exemplos/torno/sangramento-fanuc.nc` e `sangramento-siemens.mpf`, `tests/.../Cam/trabalhos-referencia/torno-eixo.nc`, testes abaixo, `docs/tarefas/CODE-BEDAME-RAIO-01.md` (ficha nova, à parte).
**Testes:**
- Aprovados: suíte do Core inteira, 2697 (2 pulados de sempre).
- Reprovados: nenhum.
- Não executados: `Step.Tests` (STEP não mudou).
- Teste mestre (8 G-codes): verde, com `torno-eixo.nc` regenerado (só o Z do canal, −3 mm), autorizado pelo Igor em 14/12 ("podemos descartar G-codes que não servem mais").
- Testes alterados (autorização do Igor em 14/12, cartão "Sim, mudar todos"): `LatheGrooveCamTests` (Covers e 3 asserções de Z), `LathePartingTests` (Z−30 → Z−33 em 2 testes), `LatheToolTypesTests` (CutOf, inserto de 0 a +3, lâmina centrada em +1,5, canal de −24 a −20; um teste renomeado para `Parting3mm_InsertOccupiesZ0ToPlus3_...`), `Avisos01Tests` (o bedame radial no canal de face deixou de bater no G00; renomeado para `T1ComBedameRadialNoCanalDeFaceUsaOSetupSalvo`), `T1CodeTests` (fundo do canal conferido em Z−24,5), `CodeTorno02Tests` (aresta até 0,2 mm abaixo da face; novo teste da face do bedame).
**Limitações e pendências:**
- O cabeçalho da T1 continua `REF FRENTE` no bedame (vem do banco `aresta-frente`); hoje o CAM e o Code sempre usam o canto do lado da placa. Decidir se FRENTE/TRAS somem do bedame ou passam a escolher o canto.
- Programas de bedame feitos antes desta mudança (pelo canto da face) agora simulam 3 mm deslocados.
- O .exe usa o mesmo CAM e o mesmo desenho: conferir canal e sangria no CAM do desktop quando o Igor voltar ao PC.
- Fotos: `code-torno-02/depois-3d-canto.png` (3D) e `desenho-2d-canto.png` (cadastro), feitas headless.
**Como validar:** prévia do PR, Code web, Exemplos → Peças de teste → T1 → Simular → 3D.
1. Ir até o canal (T3): a linha de centro encosta na face de cima do bedame, e o bedame fica do lado da face em relação ao ponto programado.
2. Setup → T2/T3 bedame: o ponto vermelho no canto da esquerda (lado da placa).
3. O canal de alívio da T1 sai de Z−21 a Z−25, como antes.
