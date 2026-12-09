# Plano CAM-DESK-01: próximas fichas do CAM do desktop
Tamanho: plano (só documento) · Base: origin/dev em cc6c98a · Ramo: claude/project-thread-ykhajv
Objetivo: ordenar o que está aberto no CAM do `.exe` e virar fichas executáveis, uma de cada vez, com o OK do Igor.

## O que está aberto (lido no código em cc6c98a)
1. **Canal de face com bedame radial.** O banco não tem tipo "bedame de face": só `bedame-externo` e `bedame-interno`
   (`ToolBank.cs`, `BankToolTypes`). A T1 cadastra o T8 "Bedame de face 3" como `bedame-externo`, e a simulação (AVISOS-01 S4)
   corta com a lâmina radial. Resultado: `G00 X27. Z2.` da linha 162 do `T1.nc` acusa "G00 no material". O G-code em si está certo
   para um bedame de face; o que falta é o tipo da ferramenta. O CAM também não avisa quando o canal de face usa bedame radial.
2. **Botão Novo do CAM.** Hoje (DESK-01) o primeiro clique só avisa e o segundo, em até 6 s, descarta sem salvar
   (`JobView.axaml.cs` `NewJob`, igual no `LatheJobView`). Não há controle de "alterado desde o último salvar": o aviso aparece até
   com o trabalho recém salvo, e Abrir troca o trabalho sem perguntar nada.
3. **TORNO-PERFIL-02** (Setup com castanha e folga, Validar trabalho, cotas, tabela da Sequência, maciço ou tubo): plano pronto,
   aguarda o OK do Igor (`docs/ESTADO.md`).

## Ordem proposta
| # | Ficha | Tam. | O que muda | Pronto quando (Igor no .exe) |
|---|---|---|---|---|
| 1 | CAM-NOVO-01 | P | Novo e Abrir (fresa e torno) perguntam só se o trabalho mudou desde o último salvar/abrir: "Salvar", "Descartar", "Cancelar". "Alterado" = texto do `.casillas-job` atual diferente do último salvo/aberto (sem flag nova no arquivo). Título/nó do trabalho mostra `*` quando alterado. | Trabalho salvo: Novo limpa direto. Trabalho mexido: Novo e Abrir perguntam; Cancelar mantém tudo. |
| 2 | TORNO-BEDAME-FACE-01 | G | Tipo novo `bedame-face` no banco (`BankToolType`, `ToolKind`, cabeçalho `(FERRAMENTA Tn BEDAME-FACE L3 ...)`), forma de corte axial na simulação (`LatheToolShape`: largura no X, lâmina em Z), lista de tipos do setup na web e no .exe. Canal de face com bedame radial vira "Conferir" no console. T8 da T1 passa a `bedame-face`. | T1 gera e simula sem "G00 no material"; canal de face com bedame externo mostra o aviso. Banco antigo abre igual. |
| 3 | TORNO-PERFIL-02 | G | Como no plano já pronto. | Como no plano aprovado. |

Por que essa ordem: a 1 é pequena e só de tela, fecha uma frente antiga. A 2 mexe em formato de banco e em G-code (cabeçalho), por
isso é G e vai em PR próprio. A 3 é grande e já tem plano.

## Decisões para o Igor
- **Ficha 2, testes e G-code de referência:** o `T1.nc` (peça-teste) muda a linha `(FERRAMENTA T8 BEDAME-EXTERNO ...)` para
  `BEDAME-FACE`. Precisa de autorização para mudar `tests/pecas-teste/T1/T1.nc`, `T1.casillas-ferramentas` e os testes da T1 que
  conferem o alerta (`T1Sim`/`T1Tests`). Os 8 G-codes do `CamJobGoldenTests` não mudam (nenhum usa canal de face).
- **Ficha 2, faixa de Ø:** hoje o Ø mínimo/máximo do bedame de face é digitado na operação. Proposta: continua na operação
  (sem mudar o `.casillas-job`); levar para o banco fica para depois.
- **Ficha 1:** perguntar com janela (Salvar / Descartar / Cancelar) em vez do "clique duas vezes". Mudança de tela: mando uma
  imagem de referência antes de codar.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
