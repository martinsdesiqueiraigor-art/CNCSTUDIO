# Ficha STEP-PRECISAO-01: malha mais fina no acabamento 3D e teste da ponte com o CAD
Tamanho: G, em dois PRs independentes · Aguarda o OK do Igor
Base: origin/dev em ed2fde6. O PR 1 só começa depois que o Desbaste 3D (CAM-DESBASTE-ENTRADAS-01) entrar no `dev`; conferir o commit de novo.
Objetivo: o acabamento 3D respeitar a tolerância digitada quando a peça é STEP, e descobrir se vale ler as faces exatas do CAD.
Ler: `docs/auditoria-engenharia-casillas/CAM/03-motor-geometrico.md` e `08-core-bibliotecas-dependencias.md`

## Decisões do Igor
1. **Fazer os dois PRs, só um ou nenhum.** Recomendo os dois.
2. **O PR 2 precisa de um workflow novo** no GitHub, só para compilar a ponte no Windows. `.github/workflows/` é protegido, então o OK do PR 2 inclui essa liberação. `ci.yml` e `previa.yml` não mudam.

## O que as medidas mostraram
Rascunho descartável, na nuvem (4 núcleos), com o pacote atual. O PC do Igor não foi medido. "Peça livre" é um bloco de 100 × 100 mm com superfície ondulada, criado para este teste.

Esférica Ø6. "Afunda" é quanto o percurso entra na peça em relação à superfície exata. Na peça livre, a referência foi uma malha de 0,001 mm.

| Malha | F1: afunda até | Peça livre: afunda até | Peça livre: ler o STEP | Peça livre: calcular o acabamento |
|---|---|---|---|---|
| 0,2 mm | 0,151 mm | 0,222 mm | 0,06 s | 0,9 s |
| **0,05 mm (hoje)** | **0,030 mm** | **0,061 mm** | 0,2 s | 0,4 s |
| 0,02 mm | 0,013 mm | 0,021 mm | 0,4 s | 0,6 s |
| 0,01 mm | 0,006 mm | 0,011 mm | 1,1 s | 1,0 s |
| 0,005 mm | 0,003 mm | 0,006 mm | 2,4 s | 1,7 s |

F1 com a tolerância do trabalho (0,02 mm); peça livre com 0,005 mm. Erro medido nos pontos programados. Entre um ponto e outro ele é maior, e é o que vale no aceite:

| Tolerância digitada: 0,02 mm | F1: afunda até | Peça livre: afunda até | Movimentos na F1 |
|---|---|---|---|
| Hoje: malha 0,05, percurso 0,02 | 0,043 mm | 0,067 mm | 638 |
| Só a malha fina: 0,01 e 0,02 | 0,020 mm | 0,028 mm | 740 |
| **Proposta: 0,01 e 0,01** | **0,014 mm** | **0,018 mm** | 974 |

- **A tolerância digitada não é cumprida hoje.** Na calota da F1, baixar de 0,02 para 0,002 mm não melhorou nada: nos pontos, afunda 0,030 e 0,035 mm. Quem limita é a malha. O conferidor não vê, porque compara com a mesma malha e tem folga.
- **Malha grossa no desbaste não compensa.** Na F1, a de 0,2 mm não poupou tempo e fez o conferidor acusar 1 grave. O desbaste fica como está.
- **Trocar a malha da peça inteira quebra trabalhos.** O trabalho reconhece faces e arestas pela malha de 0,05 mm. Na F1, a 0,01 mm já se perde 1 aresta; a 0,005 mm com ângulo de 0,05 rad, 11 faces. Essas operações virariam Incompletas.
- **Furos já saem com o diâmetro certo.** Os 10 furos da F1 dão o valor do CAD nas 4 casas, com qualquer malha testada. A ponte não melhora isso.

## PR 1: malha conforme a tolerância (G) · ramo ajuste-STEP-PRECISAO-01
Duas malhas do mesmo STEP:
- **Base, 0,05 mm, igual à de hoje:** tela, clique, faces, furos, bolsões, contornos, desbaste, "Usinar resto", sobra e simulação.
- **Fina, só para o Acabamento 3D:** metade da Tolerância 3D da operação, entre 0,005 e 0,05 mm; ângulo de 0,2 rad. O percurso usa a outra metade, para a soma caber no que foi digitado. O programa dessa operação fica cerca de 50% mais longo nas duas peças. Tolerâncias iguais usam a mesma malha. Peça em STL continua como hoje.

Fatias:
1. **Leitura:** ler o STEP na precisão pedida, com os mesmos giros e o mesmo topo da base. A malha fica guardada enquanto a peça estiver aberta e não vai para o arquivo.
2. **Acabamento e conferência:** Varredura em X e Nível Z usam a malha fina, e o conferidor compara essa operação com a mesma malha fina.
3. **App:** a leitura roda fora da tela. Até ela terminar, o Gerar espera, como já faz com a conferência.
4. **Avisos (Conferir), na lista que já existe:**
   - peça em STL: a precisão é a do arquivo;
   - tolerância abaixo de 0,01 mm: a malha para em 0,005 mm;
   - face escolhida não achada na malha fina: a operação usa a base e avisa.

Pode mexer: `StepMeshReader`, `Surface3D`, `CamJob`, `CamJobBuilder`, `PathCheck.Cut`, `CamStockTimeline`, `CamWarnings`, `JobView.Part3D` e quem chama a conferência no App.
Não pode mexer: bolsões, contornos, furos, desbaste, "Usinar resto", torno, Assist, Code, formato do `.casillas-job`.
Testes autorizados a mudar: nenhum. Programas de referência: nenhum previsto, porque a F1 e a F2 usam STL.
**G-code:** muda só no Acabamento 3D de peça STEP.

Pronto quando:
1. F1 em STEP, tolerância 0,02: o acabamento da calota afunda no máximo 0,02 mm contra a esfera de R16,25 do CAD, medido também entre os pontos (hoje 0,043).
2. Peça livre, tolerância 0,02: no máximo 0,02 mm, medido do mesmo jeito (hoje 0,067).
3. A F1 em STEP abre sem nenhuma face ou aresta perdida, e as outras operações dão o mesmo G-code de antes.
4. `F1.nc` e os 8 G-codes de referência ficam iguais.
5. Na nuvem, no máximo + 0,5 s na F1 e + 3 s na peça livre, sem travar a tela. Se passar, parar e avisar.

## PR 2: teste da ponte (M) · ramo ajuste-STEP-PONTE-01
Uma DLL pequena nossa, em C++, que usa o OpenCASCADE já embutido e devolve cada face com tipo, raio, eixo e área. **É só um teste: nenhuma tela ou operação passa a usar.** Não mexe nos arquivos do Desbaste 3D, então pode correr em paralelo.

**O que já funcionou, no Linux.** Uma ponte de rascunho com 32 linhas leu a F1 em 0,05 s: 73 faces (36 planos, 29 cilindros, 5 cones, 2 toros e 1 esfera), com raio e eixo. Rodou dentro do .NET, junto do pacote atual, e pesa 35 KB. **Falta provar no Windows.**

O que ela traria que a malha não dá:
- a esfera R16,25 e o filete R3 da calota separados; hoje são uma face "livre" só;
- o menor raio interno da peça, para escolher a esférica;
- cantos do canal com R3,99 cada; hoje a malha junta os dois como Ø8,004.

Numa superfície livre, ela diz só "livre" e a área; não há raio único.

Fatias:
1. **Ponte e leitura:** `src/CncStudio.Step.Native` (C++) e um leitor em `CncStudio.Step`. Também diz de qual face é cada triângulo, que o passo 3 vai precisar.
2. **Compilação:** workflow próprio, em Windows, que roda só nesse ramo. Cabeçalhos e `.lib` vêm do pacote `occt` 7.9.3 do conda-forge, com versão e hash fixos. Comparei 12 das DLLs dele com as nossas: exportam exatamente as mesmas funções.
3. **Teste no PC:** um `.exe` separado, `ponte-teste.exe`, abre um STEP e lista as faces. O Casillas não muda.

**Deu certo se tudo isto passar no Windows:**
1. F1: as 73 faces nos mesmos tipos, com raio e posição a até 0,0001 mm do que está escrito no STEP.
2. Os 10 furos batem com os que o CAM acha hoje, em diâmetro e centro.
3. Todo triângulo da malha sabe de qual face veio.
4. STEP cortado, vazio ou que não é STEP dá erro em português e não fecha o programa. Se alguma face não for lida, aparece aviso: no rascunho, um raio inválido fez uma face sumir calada.
5. Até 1 MB a mais no `.exe` e nenhuma DLL nova de terceiros.
6. Leitura das faces da F1 em até 0,5 s.

**Se um item falhar:** paramos, o PR fecha sem merge e o relatório diz por quê. O PR 1 não depende disto.

**Distribuição e licença, sem conclusão jurídica:**
- A ponte iria no mesmo `.exe` único, com as DLLs do OpenCASCADE de hoje, sem alterar nenhuma.
- Muda isto: além de um pacote pronto, passa a haver código nosso ligado direto ao OpenCASCADE (LGPL 2.1 com exceção). O aviso de terceiros precisa citar a ponte.
- Continua em aberto a origem do pacote OcctNet, que a auditoria já apontou. Antes de levar a ponte ao produto, confirmar com o advogado se a condição de 05/11 também cobre a ponte.

Pode mexer: `src/CncStudio.Step.Native/`, `src/CncStudio.Step`, `tests/CncStudio.Step.Tests`, ferramenta nova em `tools/` e o workflow novo.
Não pode mexer: Core, App, `ci.yml`, `previa.yml`.
Testes autorizados a mudar: nenhum.

## Fica para depois
- **Passo 3, com ficha própria se a ponte der certo:** menor raio da peça para sugerir a esférica; depois bolsões, rasgos e furos inclinados.
- Booleanas e ferramenta contra peça pelo OpenCASCADE: não. A simulação de hoje é o caminho.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área. No PR 1, a suíte do Core com os 8 G-codes roda uma vez antes do PR (ritmo de 20/12). O PR 2 não mexe no Core.
- `tests/CncStudio.Step.Tests` fica fora do CI: rodar à mão nos dois PRs.
- Teste existente só muda se a ficha listar. A Volta lista cada um.
- Um commit por fatia, uma de cada vez. Parar em commit limpo se algo não fechar.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão. O workflow da ponte roda sozinho no push do ramo dela.
- Tela mínima 1280×720. Peça-teste F1, em STEP.
- Volta em `docs/tarefas/STEP-PRECISAO-01-volta.md` e `STEP-PONTE-01-volta.md`, com o que não deu para conferir no Windows.
