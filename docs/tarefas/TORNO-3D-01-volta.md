## TORNO-3D-01: relatório
**Feito:**
- S1: `LatheRevolution.FromMesh` acha o eixo de giro (X, Y ou Z do modelo) pelas facetas: numa peça de revolução, a normal fica no plano do eixo. O centro do eixo sai dos anéis de vértices, e não da caixa, para um ressalto num lado não deslocar o eixo. O corte é feito pelo meio plano do eixo num meridiano da malha, então os raios saem exatos, sem a flecha das facetas. São até 8 meridianos espalhados, e fica o corte que a maioria dá: rasgo, ressalto ou furo transversal num lado não entram no perfil e viram o aviso "Não é de revolução entre Z… e Z…". A face de trás sai (a peça acaba no Z mínimo, como no DXF), e a frente fica em Z0. "Virar" troca a frente.
- S2: `LatheRevolution.Fit` junta as retinhas em retas (0,001 mm) e arcos (0,01 mm, com passos parecidos e no mesmo sentido). As medidas são arredondadas a 0,0001 mm para tirar o ruído do float do STL. A cadeia vai ao `LatheContours.FromChains`, que separa fora, face e furo como no DXF.
- S3: o `.casillas-job` grava `"model": { "file", "axis", "flipped" }` só quando o perfil veio de um 3D. Arquivo sem esse campo abre e regrava igual.
- S4 (imagem aprovada pelo Igor em 10/12): na Preparação, o cartão Peça ganhou o botão "Abrir 3D (STEP ou STL)…" ao lado do DXF. Com o perfil vindo do 3D, aparecem "Eixo de giro" (Automático, X, Y, Z) e "Virar a peça", e o título mostra "Do modelo 3D T1.stl (eixo Z)". Trocar eixo ou virar relê o arquivo guardado na memória. Num trabalho reaberto, pede para abrir o arquivo de novo. DXF e "Usar estes pontos" apagam a origem 3D. O STEP passa pelo `StepMeshReader` (o mesmo da fresa).
- S5: o `T1.stl` foi refeito pelo `gera_T1_stl.py` com o perfil de hoje: raio R2 no ombro no lugar do canal de alívio antigo, 12.240 triângulos, 75.965 mm³. O roteiro da T1 ganhou a parte J.

**Arquivos:** Core `Cam/LatheRevolution.cs` (novo), `Cam/LatheJob.cs`, `Cam/LatheJobJson.cs`; App `Modules/LatheJobView.Model3D.cs` (novo), `LatheJobView.axaml`, `LatheJobView.axaml.cs`, `LatheJobView.Props.cs`, `CamView.axaml.cs`; testes `Torno3D01Tests.cs` (13) e `PecasTeste/T1Tests.cs`; `tests/pecas-teste/T1/T1.stl` e `gera_T1_stl.py`; docs (ficha, roteiro).

**Testes:**
- Aprovados: a suíte do Core inteira em cada portão (S1+S2: 2.547; S3: 2.550; S5: 2.552, 2 pulados de antes), mais o teste mestre (8 G-codes).
- Novos: cilindro maciço; eixo X e Y fora da origem com virada; T1 girada em C# igual ao DXF; `T1.stl` (malha do Python) igual ao `T1Part`; T1 com o perfil do STL gera o `T1.nc` byte a byte; bucha com furo passante; ressalto num lado (aviso, e o perfil fica o do cilindro); modelo vazio e eixo errado; retas e arcos; ida e volta do arquivo; arquivo sem modelo; eixo desconhecido.
- Teste alterado (Igor autorizou em 10/12, cartão "Pode refazer e mudar o teste"): `T1Tests.Dxf_e_stl_da_peca` passou a aceitar o volume do STL entre 75.700 e 76.200 mm³ (antes 75.000 a 75.700), porque o `T1.stl` foi refeito com o perfil de hoje.
- Não executados: `CncStudio.Step.Tests` (o Step não mudou).
- `T1.nc` e `F1.nc` não mudaram.

**Conferido na nuvem:** app sem tela a 1280×720 (fotos em `/mnt/project-files/torno-3d-01/`). Com a T1 aberta pelo STL, a Preparação mostra "Perfil: 7 trecho(s), Z 0 a -70, Ø 28 a 46 · Do modelo 3D (eixo Z)", e o Perfil mostra fora, furo e face iguais aos do DXF.

**Não deu para conferir:** STEP de verdade (OpenCASCADE só no Windows), o seletor de arquivo do Windows e o .exe. Roteiro da T1, parte J.

**Diferenças da ficha:**
- O aviso de "não é de revolução" aparece na linha de erros da Preparação, como os avisos do DXF, e não no Validar: o Validar é calculado do trabalho, que não guarda o aviso.
- Ficou de fora, como a ficha diz: vista isométrica, web, peça excêntrica e várias peças num arquivo.

**Como validar:** roteiro da T1, parte J.
