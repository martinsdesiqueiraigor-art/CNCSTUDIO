# Ficha ASSIST-REPETE-01: o Assist não repete o que já foi usinado
Tamanho: M · Modelo: Opus 5.6
Base: origin/dev em bb171dd (PR 406) · Ramo: claude/project-thread-dcnug8
Objetivo: na 2ª fixação, e ao sugerir de novo na mesma, o plano deixa fora o que já está pronto, e mostra isso.
Imagem: `docs/mockups/ASSIST-REPETE-01.png` (aprovada pelo Igor em 29/12/2026)
**Estado: feita em 29/12/2026, com a aprovação do Igor. Relatório: `ASSIST-REPETE-01-volta.md`. Falta o teste no `.exe`.**

## A prova (29/12/2026, no Core, sem mudar o programa)
Peça de teste 200 × 40 × 20 com furo Ø10 passante, furo Ø30 passante, furo cego, janela quadrada passante e rebaixo com furo. O Assist planejou a fixação 1; a peça virou 180°; o Assist planejou de novo.

| Caso | O que o Assist sugeriu na fixação 2 | Material tirado |
|---|---|---|
| Tudo feito na 1 | Os 2 furos Ø10, o Ø30 e o contorno, todos de novo | Zero nos furos e no contorno. 117 mm³ no Ø30 (0,8%), só arredondamento da simulação |
| Tudo parado em Z-10 | As mesmas 4 | Há material: sugerir está certo |
| Furos só marcados, 2 mm | As mesmas 4 | Há material: sugerir está certo |
| Broca Ø8 no lugar da Ø10 | As mesmas 4 | A simulação vê a sobra nos furos |
| Broca Ø9,8, e contorno com 0,3 mm de sobra | As mesmas 4 | **A simulação diz zero, mas falta material** |
| Mesma fixação, sugerir duas vezes | As 6 operações em dobro | Zero nas 6 |

Nenhum aviso falou da repetição.
- **Furo cego e bolsão com fundo** não se repetem com a peça virada 180°: a boca fica embaixo e o Assist já os deixa fora.
- **Faceamento:** o Assist nunca sugere, então não repete. Com 3 mm de sobra em cima e sem facear, a conferência acusa G00 no material como aviso grave.

## Causa
`StepPlanSource` lê só a peça pronta, e `AssistPlanner` recebe as operações do trabalho aberto só para numerar o T. Nenhum dos dois olha as outras fixações nem a sobra. A sobra só entra depois, na conferência, que não acusa corte no ar.

## Regra proposta
A sobra sozinha não basta: nesta peça, a célula da simulação tem 0,5 mm e não vê 0,3 mm na parede. São duas provas:
1. **Operação:** uma operação ligada, desta fixação ou de uma anterior, fez a mesma parte. Mesmo eixo e Ø (até 0,05 mm) ou mesmo contorno, sem sobremetal, na altura toda.
2. **Sobra:** o bruto simulado não tem material ali.

| Provas | O que o Assist faz |
|---|---|
| As duas | Deixa fora e mostra "já usinado na fixação 1, op. 3". Um clique faz de novo |
| Só uma | **Continua sugerindo**, com aviso do que conferir |
| Nenhuma | Sugere como hoje. Se parte já saiu, diz, e mantém a altura toda |
| Sobra não calculada | Sugere tudo e diz que não conferiu |

Grupo de furos em parte pronto: o plano fura só os que faltam.

## O que muda para o usuário
- **Sugerir:** a parte pronta continua na lista, com "Não fazer de novo" marcada. O contorno ganha cartão.
- **Revisar e orçamento:** parte já usinada não aparece como "fora do plano" nem como falta.
- **Tudo pronto:** o Assist diz que não há o que sugerir nesta posição.
- **Mudou uma operação anterior:** o plano vence e pede para sugerir de novo.
- Trabalho com uma fixação e sem operações: plano igual ao de hoje.

## Fatias
1. **S1, Core:** achar as partes prontas, com a posição de cada fixação virada para a atual.
2. **S2, Core:** o plano usa isso. Furo dentro de bolsão já feito começa no fundo do bolsão, para não recusar a broca por comprimento.
3. **S3, tela:** Sugerir e Revisar, como na imagem.

Pode mexer: `src/CncStudio.Core/Assist/`, `src/CncStudio.App/Modules/AssistView*.cs`, `JobView*.cs` e `CamView.axaml.cs` (só para passar a sobra e as fixações), `MainWindow.Modules.cs`, documentos.
Não pode mexer: G-code, formato do arquivo, `CarriedStock`, `StepPlanSource` (é da Etapa 2), ponte do OpenCASCADE.
Testes autorizados a mudar: nenhum.
Testes novos: os 6 casos da tabela; peça virada 90°; furo em bolsão já feito; grupo de furos em parte pronto; operação desligada não conta; sem sobra calculada; plano igual ao de hoje sem operações.

## Limites
- Vale para a fresa, com a peça em STEP ou STL. Torno fica fora.
- Só compara o programado e o simulado. Não sabe se a peça foi mesmo cortada nem a medida real.
- Parte feita em duas metades, uma de cada lado, sai com aviso, não como pronta.
- Não sugere fixações nem divide operações entre elas.

## Achado à parte, fora desta ficha
**Janela passante que não é redonda some do plano sem aviso.** Na peça de teste, o quadrado 20 × 20 não virou operação nem nota. A Etapa 2 da PECA-EXATA-01 refaz essa leitura e é o lugar certo para corrigir. Entra na lista de defeitos no PR desta ficha.

Pronto quando (o Igor no .exe):
1. Peça com furo passante e contorno feitos na fixação 1: na 2, virada 180°, os dois aparecem como já usinados e não entram no programa.
2. Trocar a broca da fixação 1 por uma 0,2 mm menor: o furo volta a ser sugerido, com aviso.
3. No cartão de uma parte já usinada, escolher uma estratégia põe a operação de volta no plano.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 no fim.
- PLANO-MESTRE e lista de defeitos no mesmo PR.
- Volta em `docs/tarefas/ASSIST-REPETE-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
