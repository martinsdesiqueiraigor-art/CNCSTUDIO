# Ficha TORNO-PERFIL-02: barra ou tubo, castanha com folga, Validar, cotas e tabela da Sequência
Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em ec44cfd · Ramo: claude/project-thread-ykhajv · Pasta: nuvem (Igor sem PC)
Objetivo: fechar o que a TORNO-PERFIL-01 deixou para depois: bruto maciço ou tubo, castanha com folga conferida, botão Validar com veredito, cotas no desenho e a tabela da Sequência.
Ler: @docs/tarefas/TORNO-PERFIL-01-volta.md, @src/CncStudio.Core/Cam/LatheJob.cs, @src/CncStudio.Core/Cam/LatheFixation.cs
Pode mexer: `src/CncStudio.Core/Cam/Lathe*.cs`, `src/CncStudio.App/Modules/LatheJobView*.cs`, `src/CncStudio.App/Modules/LatheProfileView.cs`, testes novos em `tests/CncStudio.Core.Tests/`, `docs/testes/T1-roteiro.md`
Não pode mexer: a fresa, a web, o banco de ferramentas, os 8 G-codes do teste mestre.
Testes autorizados a mudar: nenhum (todas as fatias só acrescentam; se algum teste antigo quebrar, paro e pergunto).
Pronto quando (o Igor no .exe):
1. No Bruto escolho "Barra maciça" ou "Tubo" (Ø interno); o tubo aparece no desenho e na simulação, e o Faceamento já começa do Ø interno.
2. Com a castanha preenchida (Ø, comprimento preso) e a "Folga das castanhas", uma operação que passa perto demais fica "Conferir" com o motivo e a distância; o desenho mostra as castanhas.
3. O botão Validar dá uma linha de veredito ("Tudo certo: 9 operações, 0 G00 no material, 0 perto da castanha" ou a lista do que falta, com clique que leva à operação).
4. "Cotas" no desenho mostra Ø e Z de cada trecho do contorno; a aba Sequência mostra a tabela das operações (nº, tipo, T, faixa de Ø e Z, rpm ou Vc, avanço, tempo, estado com motivo).
5. Trabalho antigo abre e gera igual; T1 passa pelo roteiro.
Decisões já tomadas: Igor escolheu fazer a PERFIL-02 em 10/12/2026 (cartão no fio do CAM desktop).

## Fatias
| # | Fatia | O que muda | Arquivo (formato) | Teste |
|---|---|---|---|---|
| S1 | Barra ou tubo | `LatheJobStock.InnerDiameter` (opcional). Chave `innerDiameter` só quando houver. Tela do Bruto: "Barra maciça / Tubo". Vai para o pacote do Code (tubo já existe lá) e vira o Ø interno padrão do Faceamento novo (o já digitado não muda). | sim, chave nova opcional | ida e volta do JSON; arquivo antigo igual; pacote do Code com tubo; Validate (Ø interno < Ø externo) |
| S2 | Castanha com folga | `LatheFixation.JawClearance` (opcional, mm). Core: `LatheJawCheck` mede, para cada operação gerada, a menor distância do percurso (avanço e G00, com o raio da ponta) até a caixa das castanhas (do fundo do bruto até o comprimento preso, do Ø de fixação para fora). Abaixo da folga: aviso "Conferir: passa a 1,2 mm da castanha (folga 3 mm)". Sem castanha ou sem folga: nada é conferido, e o Validar diz isso. Desenho: castanhas em cinza. | sim, chave nova opcional | caso perto, caso longe, sem dados = sem aviso, T1 sem aviso |
| S3 | Validar e veredito | Botão "Validar" no topo do trabalho: gera, simula pelo Core (o mesmo do Code) e mostra uma linha de veredito + lista (incompletas, G00 no material, perto da castanha, rotação acima do fuso). Cada item leva à operação. | não | veredito da T1; trabalho com erro de cada tipo |
| S4 | Cotas no desenho | Caixa "Cotas" no `LatheProfileView`: Ø de cada cilindro/ombro e Z de cada mudança, sem sobrepor (pula a cota que não cabe). | não | só tela (foto) + teste da lista de cotas no Core |
| S5 | Tabela da Sequência | Nova aba "Sequência" no nó Operações: tabela com nº, tipo, T, faixa Ø/Z, rpm ou Vc, avanço, tempo e estado com motivo. Clique abre a operação. Dados vêm de `LatheJobInfo` (já existe para a árvore). | não | linhas da T1 no Core; foto |

Ordem: S1 → S2 → S3 (usam um ao outro), depois S4 e S5. S3, S4 e S5 mudam tela: antes de codar mando uma imagem de referência de cada para o Igor aprovar (pode ser uma só com as três).
Uma fatia por commit; PR rascunho para o `dev` com as cinco, ou PR parcial se parar no meio.

## Fora desta ficha
Vínculos (entradas e saídas) e peça STEP de revolução (TORNO-3D-01). Aviso de peça que não é de revolução fica com a TORNO-3D-01.

## O que não dá para conferir na nuvem
3D do tubo e das castanhas no .exe (vejo o desenho 2D e a simulação pelo Core, e tiro fotos do app sem tela). Fica na lista para o Igor quando voltar ao PC.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
