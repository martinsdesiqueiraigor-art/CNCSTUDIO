# Ficha TORNO-RAIO-PONTA-01: simulação de torno não corta além da ponta pelo raio
Tamanho: G (simulação do que a máquina faz, Core usado por Code web e .exe) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 5e42a04 · Ramo: ajuste-TORNO-RAIO-PONTA-01
Objetivo: o raio da ponta da pastilha deixa de "alargar" o corte em Z; a peça simulada fica igual com R0,2 ou R1,6 nas faces e ressaltos.
Ler: @src/CncStudio.Core/Simulation/TurningSimulator.cs (CutPiece) · @src/CncStudio.Core/Simulation/TurningStock.cs (Cut) · @src/CncStudio.Core/Scene/LatheToolShape.cs (CutOf, CuttingInsert)
Pode mexer: os 3 arquivos acima e testes novos em tests/CncStudio.Core.Tests
Não pode mexer: G-code gerado pelo CAM, compensação da fresa (PathPostProcessing), desenho 3D da ferramenta
Testes autorizados a mudar: nenhum ainda (Web01SetupTests linhas 68-70 e LatheToolTypesTests 161-162 conferem CutSpec.HalfWidth; se o campo mudar de sentido, pedir OK ao Igor)

## Diagnóstico (20/12)
- No torno a simulação não aplica G41/G42 (MachineExecutor.SetCompensation zera o raio quando é torno): o percurso é o programado, e o ponto programado vale como a ponta teórica da pastilha. Isso está certo.
- O erro está no carimbo: em TurningSimulator.CutPiece, a cada ponto do percurso roda TurningStock.Cut(z, x, HalfWidth), e HalfWidth = raio da ponta (CornerRadius do setup, 0,4 se vazio). Cut tira um retângulo de Z−r até Z+r, até o raio X. Ou seja, o raio vira meia largura de corte centrada no ponto programado.
- Efeito: em toda parada de Z (fim de passe num ressalto, faceamento, chanfro) a simulação come r a mais em Z: 0,2 mm com R0,2, 1,6 mm com R1,6, 0,4 mm sempre que o raio está vazio. É o que aparece nos prints.
- Com pastilha cadastrada (CODE-TORNO-01) a varredura do polígono já corta pela ponta teórica (canto vivo na origem); o carimbo continua rodando junto e é ele que passa do ponto.
- Conclusão: bug da simulação, não compensação. Na máquina, com G42 ou sem, a pastilha nunca passa da ponta teórica em Z nem em X; o raio só arredonda o canto (deixa material no canto interno e nos chanfros, se o programa não compensar).

## Fatias
S1. Carimbo pela ponta: no torneamento externo/interno, o corte vai só até o ponto programado em Z (largura para o lado da pastilha, não para os dois lados). Com pastilha cadastrada, não carimbar (a varredura basta), como já é com bedame de raio (InsertOnly).
S2. Raio na pastilha: arredondar o canto da ponta do polígono da varredura com o raio do setup, tangente às duas arestas, com a ponta teórica na origem (quadrante pelo lado: externo/interno). Assim o canto interno e o chanfro mostram o resto real do raio sem compensação.
S3. Testes novos: mesmo passe com ressalto em Z−20 e R0,2 vs R1,6: o bruto em Z−20,5 não pode ser cortado em nenhum dos dois; com R1,6 sobra o arco no canto interno. T1 sem mudança de G-code; golden 8 intactos.

Pronto quando (Igor no celular/web, depois no .exe):
1. O programa dos prints, com R0,2 e R1,6, para no mesmo Z no ressalto.
2. T1 simula sem avisos novos e "sem problemas".
3. Com R1,6 e programa sem G42, o canto interno fica com o arco (verificação, não garantia).

Decisões já tomadas: nenhuma. Pendente do Igor: S2 entra nesta ficha ou fica para depois (S1 sozinho já resolve o que ele viu).

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste T1 no fim.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
