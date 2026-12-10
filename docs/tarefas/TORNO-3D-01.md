# Ficha TORNO-3D-01: perfil do torno a partir de STEP/STL de revolução
Tamanho: G (formato do .casillas-job e geometria no Core) · Modelo: Opus
Base: origin/dev em 7814086 · Ramo: claude/project-thread-ykhajv · PR rascunho para o `dev`
Objetivo: no CAM do torno, abrir a peça em STEP ou STL e sair com o mesmo perfil (fora, face e furo) que hoje vem do DXF, com aviso do que não é de revolução.
Ler: `src/CncStudio.Core/Cam/LatheContours.cs`, `src/CncStudio.Core/Cam3D/StlReader.cs`, `src/CncStudio.Step/StepMeshReader.cs`
Pode mexer: `src/CncStudio.Core/Cam` (novo `LatheRevolution.cs`), `src/CncStudio.Core/Cam/LatheJob*.cs`, `src/CncStudio.App/Modules/LatheJobView*`, `src/CncStudio.App/MainWindow.Modules.cs`, `tests/CncStudio.Core.Tests`, `tests/pecas-teste/T1`, `docs/testes/T1-roteiro.md`
Não pode mexer: pós e ciclos do torno, os 8 G-codes de referência, web (fica para outra ficha)
Testes autorizados a mudar: nenhum (os testes do T1 com DXF continuam iguais)

Pronto quando (o Igor no .exe, quando voltar ao PC):
1. Preparação do torno tem "Abrir 3D (STEP/STL)" ao lado do DXF. Abrir `T1.stl` dá o mesmo perfil do `T1.dxf` (cotas iguais na aba Perfil, 0,01 mm).
2. Uma peça com rasgo de chaveta ou furo transversal abre com o aviso "Não é de revolução entre Z… e Z…: usado o maior raio".
3. O eixo é achado sozinho (X, Y ou Z do modelo). Dá para trocar o eixo e virar a peça (frente em Z0) por dois campos.
4. Salvar e reabrir o trabalho mantém a origem 3D (nome do arquivo, eixo, virada). O código gerado do T1 não muda.

Decisões já tomadas:
- Só desktop. A web fica para outra ficha.
- O STEP passa pelo leitor de malha que já existe (`StepMeshReader`). O STL é lido direto.
- O perfil sai como linhas e arcos (arcos reconhecidos com tolerância de 0,01 mm), para o código não virar centenas de retinhas.

## Fatias
- **S1 Core: eixo e meia-seção.** `LatheRevolution.FromMesh(mesh, eixo?, virar)`. Acha o eixo pelos 3 eixos do modelo (seções redondas). Corta a malha pelo plano do eixo e devolve a meia-seção (Z, raio). Compara 4 ângulos (0°, 90°, 180°, 270°) e lista os trechos que não são de revolução. Testes com malhas feitas no teste (cilindro, degraus, furo, chanfro, rasgo).
- **S2 Core: linhas e arcos.** Junta as retinhas da malha em retas e arcos (0,01 mm). Entrega a cadeia ao `LatheContours.FromChains`, que já divide fora, face e furo. Teste: `T1.stl` (feito agora por revolução do perfil do `T1.dxf`) dá o perfil do DXF com diferença de até 0,01 mm.
- **S3 Arquivo do trabalho.** `.casillas-job` guarda a origem 3D (arquivo, eixo, virada). Teste de ida e volta; arquivo sem esse campo abre como hoje.
- **S4 Tela.** Botão "Abrir 3D (STEP/STL)" na Preparação; campos Eixo (Auto/X/Y/Z) e "Virar peça"; avisos na lista do Validar. Começa por uma imagem de referência para o seu OK. Fotos no Linux sem tela (1280×720).
- **S5 T1 e Volta.** `T1.stl` em `tests/pecas-teste/T1`, roteiro da T1 com a parte do 3D, Volta. O STEP da T1 continua pendente (não há gerador de STEP na nuvem).

## O que não dá para conferir na nuvem
O STEP de verdade (OpenCASCADE só roda no Windows do Igor; o `CncStudio.Step.Tests` fica fora do CI) e a vista 3D (OpenGL sai em branco no Linux sem tela).

## Fica de fora
Vista isométrica da peça no CAM, web, várias peças no mesmo arquivo, peça fora do eixo (excêntrica).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
