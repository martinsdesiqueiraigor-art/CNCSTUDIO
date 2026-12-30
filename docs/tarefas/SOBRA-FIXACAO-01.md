# Ficha SOBRA-FIXACAO-01: o sobremetal pequeno chega certo na fixação seguinte
Tamanho: M · Modelo: Opus 5.6 no plano e na execução
Base: origin/dev em 80d9a06 (PR 411 dentro) · Ramo: ajuste-SOBRA-FIXACAO-01 · Pasta: C:\Projetos\_worktrees\SOBRA-FIXACAO-01
Objetivo: quando uma fixação deixa sobremetal por fora da peça, a seguinte recebe essa medida, e não a da peça pronta.
Ler: `src/CncStudio.Core/Cam/CamFixtures.cs` (`LeftoverBox`, linhas 377 a 458), `tests/CncStudio.Core.Tests/CamFixacoes2Tests.cs`, `tests/CncStudio.Step.Tests/PecaInteira01AF3Tests.cs`
Pode mexer: `src/CncStudio.Core/Cam/CamFixtures.cs`, testes novos, documentos da tarefa, PLANO-MESTRE e lista de defeitos (entra como N24).
Não pode mexer: percursos, pós, formato do arquivo, telas, simulação do Code.
Testes autorizados a mudar: nenhum. G-codes de referência: nenhum muda.

## O defeito, provado
A sobra é medida numa grade: o maior lado do bruto dividido por 400. Um lado a até 2 células da peça pronta é tratado como pronto (`Snap`, linha 451). Um sobremetal pequeno cai nessa faixa e some.

| Peça | Sobremetal | A fixação seguinte recebe | O certo |
|---|---|---|---|
| F3, contorno em duas metades | 0 | 140 × 90 | 140 × 90 |
| F3 | 0,3 | 140 × 90 | 140,6 × 90,6 |
| F3 | 0,5 | 140 × 90 | 141 × 91 |
| F3 | 0,7 | 140 × 91,8 | 141,4 × 91,4 |
| F3 | 1 | 141,84 × 91,8 | 142 × 92 |
| 200 × 40 × 20 | 0,3 e 1 | 200 × 40 | 200,6 × 40,6 e 202 × 42 |

O corte de acabamento segue a peça e sai certo. Ficam errados o bruto mostrado, o zero pelo bruto e a conferência de rápido no material.

## A correção
1. No lado em que o contorno deixou sobremetal, a medida é a da peça mais o sobremetal digitado na operação.
2. Se outra operação acabou o mesmo lado depois, vale a última.
3. No lado acabado na medida, continua a medida exata da peça, como hoje.
4. Na dúvida, vale a medida maior, nunca a menor.
5. A forma da sobra no 3D continua vindo da simulação. A ficha confere se ela não contradiz a medida.

## Pronto quando
1. As linhas da tabela acima dão a medida certa em 0,01 mm, com a peça virada e na mesma posição.
2. Sobremetal só em parte dos lados: cada lado sai com a sua medida.
3. Salvar e abrir o trabalho dá a mesma sobra.
4. Suíte do Core e teste mestre (8 G-codes) verdes, e os testes da F3 rodados à mão.
5. No `.exe`: F3 com 0,5 mm no contorno das fixações 1 e 2. A fixação 3 mostra bruto de 141 × 91 × 30.

Fora desta ficha: o campo "Deixar sobremetal nesta fixação" e a marca do tratamento térmico, que são das telas novas.

Decisões já tomadas: ficha aprovada pelo Igor em 29/12, junto com as 9 telas.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título. Aqui é uma fatia só.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Peça de teste: só a F3.
- Volta em `docs/tarefas/SOBRA-FIXACAO-01-volta.md`: o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
