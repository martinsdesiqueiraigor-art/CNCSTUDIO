# Ficha DESK-INICIO-01: Início do Code e Exemplos no desktop
Tamanho: P · Modelo: Opus
Base: origin/dev em 27fa782 · Ramo: claude/desk-inicio-01
Objetivo: a aba Arquivo do .exe vira o Início do Code da imagem 07 e os Exemplos abrem numa janela como a imagem 05.
Ler: project files desk-telas-02/05-exemplos.png e 07-inicio-do-code.png
Pode mexer: src/CncStudio.App (MainWindow.axaml, MainWindow.Ribbon.cs, MainWindow.axaml.cs, pasta nova Start/)
Não pode mexer: Core, samples/, arquivos protegidos
Testes autorizados a mudar: nenhum
Decisão do Igor: "Sim" (20/12) depois da explicação da INICIO.

Pronto quando (o Igor no .exe):
1. Abrir o .exe sem arquivo mostra o Início: Novo programa (Fresa Fanuc, Fresa Siemens, Torno Fanuc, Torno Siemens), Recentes em cartões (Todos/Fresa/Torno, Limpar lista), Abrir programa, Exemplos, Comparar dois, Folha de setup, Salvar, e a área de arrastar arquivo.
2. Exemplos abre uma janela com Peças de teste (F1, T1) e as listas por controle, busca e prévia; "Abrir exemplo" abre numa aba nova sem mudar o original.
3. Arrastar um .nc/.mpf/.tap/.txt para a área abre o programa.

## Fatias
- **S1 Início.** Página Arquivo refeita: título, "Abrir programa…" laranja, cartão NOVO PROGRAMA (4 modelos com só o começo do programa: Fanuc `G21 G17/G18 …`, Siemens `G17/G18 G90 G71`), cartão de botões, área de arrastar, Recentes em cartões (nome, máquina e controle lidos do texto, data do arquivo, linhas). Ao abrir sem arquivo, o .exe mostra o Início (antes abria o EXEMPLO.nc).
- **S2 Exemplos.** Janela com as pastas de `samples` (peças de teste, Fanuc fresa/torno, Siemens fresa/torno, ferramentas de torno, macros, Academy), busca, prévia com o comentário do começo do arquivo e "Abrir exemplo".
- **S3 Fotos F1 e Volta.**

## Fora desta ficha
- "Receber da máquina" (vem na DESK-DNC-01), "Do Casillas CAM", Torno MCS 500 no Novo (sem modelo real no repositório; fica para a ficha de ciclos MCS), tempo de máquina nos cartões (precisaria simular cada arquivo).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Ritmo combinado em 20/12: suíte do Core uma vez no fim; fotos só do F1, numa rodada no fim.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720.
- Volta em `docs/tarefas/DESK-INICIO-01-volta.md`.
