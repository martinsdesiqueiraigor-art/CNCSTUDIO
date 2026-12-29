# Ficha ASSIST-BREP-01: o Assist reconhecer a peça pelas faces do STEP
Tamanho: G, em duas partes com PR próprio · Modelo: Opus 5.6 no plano e onde a tabela diz; Sonnet 5.6 no resto
Base: origin/dev em 7537978. Só começa depois que a correção da 2ª fixação e dos zeros do Siemens entrar no `dev`; conferir o commit de novo.
Ramos: ajuste-ASSIST-BREP-01A e ajuste-ASSIST-BREP-01B · Pasta: C:\Projetos\_worktrees\<ID>
Objetivo: o Assist entender furos com rebaixo, bolsões e degraus abertos, e raios internos da peça, em vez de deixá-los de fora.
Ler: `docs/tarefas/STEP-PONTE-01-volta.md` e `docs/auditoria-engenharia-casillas/ASSIST/reconhecimento-geometrico.md`

**Situação: aguarda o OK do Igor. Nenhum código foi escrito.**

## O que o B-Rep resolve e o que não resolve
B-Rep é o sólido exato dentro do STEP: cada face com tipo, raio e eixo. Hoje o Assist recebe só triângulos e deduz as faces.

- **Ganho:** reconhecer a forma. Ele separa faces que os triângulos juntam. Na calota da F1, a esfera R16,25 e o filete R3 hoje são uma superfície só.
- **Sem ganho:** medida de furo. Os 10 furos da F1 já saem com o diâmetro certo.
- **Parte do que falta não depende do B-Rep.** O CAM já usina bolsão aberto de um lado (CAM-ABERTO-01); o Assist só não usa. Por isso a Parte A vem antes e não espera o parecer da licença.

| Na peça | Hoje | Depois da Parte A | Depois da Parte B |
|---|---|---|---|
| Furo comum | Sugere | Igual | Igual |
| Furo com rebaixo | Duas brocas; o fundo do rebaixo sai cônico (defeito C7) | Broca no furo e fresa no rebaixo | Também diz se há escareado ou fundo de broca |
| Furo inclinado | Até uns 8° passa por vertical; acima disso, fora | Fora, com Ø e ângulo no aviso | Igual, com o eixo exato |
| Bolsão aberto de um lado | Fora, com aviso | Sugere | Igual |
| Degrau de um lado só | Fora, com aviso | Sugere, se nada mais alto ficar no caminho | Igual |
| Parede inclinada no bolsão | O leitor não confere | Igual a hoje | Avisa que sobra material |
| Raio no fundo do bolsão | "Superfície curva", sem medida | Igual a hoje | Diz o raio e a maior esférica que cabe |
| Raio de canto (vertical) | Lido dos triângulos | Igual | Exato, um valor por canto |

O caso do furo inclinado foi lido no código, não rodado.

## Parte A: sem B-Rep (pode começar antes do parecer)

| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| A1. Bolsão e degrau abertos de um lado | O bolsão aberto da F1 entra no plano, pela mesma conta que o CAM já usa | Opus 5.6 |
| A2. Furo com rebaixo | Fundo do rebaixo plano, feito com fresa. Sem fresa que caiba, fica na lista do que falta | Opus 5.6 |
| A3. Furo inclinado | Nenhum furo torto é furado como reto. Limite proposto: 0,5°, no Assist e na furação do CAM | Sonnet 5.6 |
| A4. Fechamento | F1 inteira gerada e simulada, e `docs/produtos/assist.md` corrigido (C13) | Sonnet 5.6 |

- A1 depende do bruto: sem ele, a operação entra e o CAM pede o bruto para gerar, como já acontece no degrau.
- Se outra parte da peça estiver no caminho da saída, a operação fica fora, com aviso.

Pode mexer: `src/CncStudio.Core/Assist/`, a regra de inclinação em `HoleRecognizer.cs` e `JobFromGeometry.cs`, testes novos e `docs/produtos/assist.md`.
Não pode mexer: fixações e zeros do CAM, pós, Code, torno, formato do `.casillas-job`, workflows.

**Testes autorizados a mudar** (só com o OK desta ficha), todos em `AssistStepF1Tests.cs`:
- `Bolsao_aberto_fica_fora_com_aviso`: passa a esperar o bolsão no plano.
- `Plano_da_F1_usa_as_ferramentas_do_armario_na_ordem_certa` e `Aplicado_no_CAM_gera_sem_erro_e_deixa_o_bolsao_no_fundo_do_modelo`: ganham a operação nova, e a ordem anda.

Pronto quando (o Igor no .exe):
1. F1 em STEP: o bolsão aberto aparece em Sugerir, e o programa gera e simula sem rápido no material.
2. Peça com furo Ø8 e rebaixo Ø16 × 5: broca Ø8 e fresa no rebaixo, com o fundo plano na simulação.
3. Peça com furo a 5°: nenhuma furação sugerida, e o aviso diz o Ø e o ângulo.
4. DXF e os 8 G-codes de referência saem iguais aos de antes.

## Parte B: com B-Rep (espera o parecer da licença)

**O que espera:** levar a ponte e as faces exatas para o produto, ou seja, toda a Parte B. O plano mestre exige o parecer antes.
**O que perguntar ao advogado:**
1. A liberação de 05/11 cobre também código nosso ligado direto ao OpenCASCADE (LGPL 2.1 com exceção)?
2. A ponte pode ir dentro do `.exe` único, como as outras DLLs?
3. A origem pouco clara do pacote OcctNet.Wrapper (defeito D12) impede algo?

Se a resposta for não, a Parte A continua valendo e a Parte B para.

| Fatia | O que o Igor ganha | Quem faz |
|---|---|---|
| B1. Ligar as faces exatas às da malha | Nada na tela; é a base e a prova de que funciona | Opus 5.6 |
| B2. Ponte dentro do programa | O `.exe` lê as faces ao abrir o STEP, sem travar a tela | Opus 5.6 |
| B3. Furos pelo eixo | Cada furo descrito inteiro: rebaixo, escareado, fundo de broca, inclinação | Sonnet 5.6 |
| B4. Raios internos e paredes | Menor raio de canto e de fundo de cada bolsão, a maior fresa que cabe, e aviso de parede inclinada | Opus 5.6 |
| B5. Fechamento | F1 e um STEP real de cliente, com o tempo de leitura medido | Sonnet 5.6 |

**B1, como ligar:**
- A malha de hoje continua sendo a base. As operações salvas acham a face por ela, então nada se perde nos trabalhos e **nada novo vai para o arquivo**. Malha mais fina na peça inteira quebra essas referências e não será usada.
- A ponte diz de qual face do CAD é cada triângulo dela. Cada triângulo da malha de hoje recebe a face exata que está no mesmo lugar e com a mesma direção.
- Uma região da malha pode ter várias faces exatas (a calota da F1) e uma face exata pode cair em várias regiões. A ligação guarda as duas coisas.
- Giro e zero da peça valem também para eixos e centros exatos.
- **Parar se** algum triângulo da F1 ficar sem face ou com a face errada. Isso ainda não foi medido, e é o maior risco da Parte B.

**B2, o que exige:** fixar a versão do Visual C++, citar a ponte no aviso de terceiros e mudar o workflow que monta o programa. `.github/workflows/` é protegido: a liberação será pedida nessa hora.

**B3 e B4 só reconhecem e avisam onde não há operação 2D.** Escareado, raio de fundo e parede inclinada aparecem com a medida na lista do que falta. Nenhuma operação 3D é criada aqui.

Pode mexer: `src/CncStudio.Step.Native`, `src/CncStudio.Step`, `src/CncStudio.Core/Assist/`, a leitura do STEP em `JobView.Part3D.cs` e `JobView.Geometry.cs`, avisos de terceiros e o workflow liberado.
Não pode mexer: percursos do CAM, pós, Code, torno, formato do `.casillas-job`.
Testes autorizados a mudar: nenhum previsto.

Pronto quando (o Igor no .exe):
1. F1 em STEP: o Assist mostra a esfera R16,25 e o filete R3 separados.
2. Peça com escareado: o aviso diz o diâmetro e o ângulo, em vez de "superfície curva".
3. Bolsão com raio no fundo: aparece o raio e a maior esférica que cabe.
4. As operações de antes, os furos e os 8 G-codes ficam iguais.
5. A F1 abre com no máximo 0,5 s a mais, sem contar a primeira carga. No teste da ponte, ela levou 0,1 s.

## Quando não há STEP, ou a leitura exata falha
- **DXF:** igual a hoje; só tem contorno, e a profundidade é digitada.
- **STL:** só tem triângulos. Não usa a Parte B.
- **Ponte ausente ou com erro:** o Assist segue pelos triângulos e avisa. Nunca trava.
- **STEP que grava cilindro como superfície livre** (alguns CADs fazem isso): vale o que os triângulos mostram nessa face.

## Decisões do Igor
1. Aprovar a Parte A, com os três testes listados. **Recomendo.**
2. Pedir o parecer com as três perguntas. **Recomendo já**, porque depende de terceiro.
3. A Parte B só pede OK depois do parecer.

## Próximos passos, cada um com ficha própria
1. **Não repetir na 2ª fixação o que já foi usinado: antes desta ficha.** É pequeno, não usa B-Rep e evita programa errado.
2. **Plano 3D simples (desbaste, resto e acabamento): entre a Parte A e a B.** As regiões curvas já são achadas pelos triângulos, e as operações já existem no CAM.
3. **Sugerir as fixações: depois da Parte B.** Precisa saber por qual lado cada forma abre, e as faces exatas dizem isso melhor.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Na Parte B, rodar à mão `tests/CncStudio.Step.Tests`, que fica fora do CI.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Usa os cartões e avisos que o Assist já tem; se precisar de tela nova, imagem aprovada antes. Peça-teste F1 no fim de cada parte.
- Cada PR atualiza o PLANO-MESTRE e a lista de defeitos (C7 e C13 na Parte A).
- Volta em `docs/tarefas/ASSIST-BREP-01A-volta.md` e `ASSIST-BREP-01B-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
