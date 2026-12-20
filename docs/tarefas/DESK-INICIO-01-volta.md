# Volta DESK-INICIO-01: Início do Code e Exemplos no desktop

Base: `origin/dev` em 27fa782 · Ramo: `claude/desk-inicio-01` · O Igor disse "Sim" em 20/12.

## O que mudou
S1 e S2 foram num commit só, porque a página nova chama a janela de Exemplos.

- **Início** (aba Arquivo, imagem 07):
  - Título com o botão laranja "Abrir programa…".
  - NOVO PROGRAMA com Fresa · Fanuc, Fresa · Siemens, Torno · Fanuc e Torno · Siemens. Cada um traz só o começo do programa (por exemplo `% / O2000 / G21 G18 G40 G99 / … / M30 / %`), com o cursor na linha em branco. A aba vazia do começo é reaproveitada.
  - Botões Exemplos, Comparar dois, Salvar, Salvar como…, Folha de setup e Vazio.
  - Área de arrastar arquivo (.nc, .mpf, .spf, .tap, .txt, .cnc, .iso, .ngc).
  - Recentes em cartões: desenho simples (placa ou eixo), máquina e controle lidos do texto, data do arquivo e linhas. Filtros Todos/Fresa/Torno e "Limpar lista". Arquivo apagado aparece como "arquivo não encontrado" e sai da lista ao clicar.
- **Abrir o .exe sem arquivo** mostra o Início. Antes abria o EXEMPLO.nc.
- **Exemplos** (janela, imagem 05):
  - Mostra os 75 arquivos de `samples`: peças de teste F1 e T1, Fanuc fresa, Fanuc torno, Siemens fresa, Siemens torno, peças de torno com ferramentas, macros, Academy e gerais.
  - O código e o nome saem do nome do arquivo.
  - Tem busca, prévia com o comentário do começo do arquivo e as linhas, e "Abrir exemplo" (duplo clique também abre). O exemplo abre como exemplo, e o original não muda.
- O menu "Exemplos ▾" e o "Recentes ▾" antigos saíram, porque foram trocados pela janela e pelos cartões.

## Conferido (sem tela, 1280×720; fotos em project files `desk-inicio-01/fotos/`)
- O .exe abre no Início (foto 1). Com 6 recentes aparecem 6 cartões, e o PECA.nc inexistente mostra "arquivo não encontrado" (foto 2). O filtro Torno deixa 3 cartões (foto 3).
- Novo Torno · Fanuc mostra o texto acima com o cursor na linha 4, numa aba só (foto 4).
- Exemplos: 75 itens. A busca "rosca" deixa 7 (fotos 5 e 6).
- Testes: só tela, nenhum teste do Core mexido. A suíte completa fica para a Prévia do dev, como o Igor combinou em 20/12. O App compila sem erro.

## Não deu para conferir
- Arrastar arquivo de verdade (sem mouse no modo sem tela), clique duplo e Esc na janela, e o .exe no Windows.
- O programa novo de torno fica "Fresa (automático)" até aparecer T0101, G71 etc. É a detecção do Core de sempre, nada mudou.

## Fora desta ficha
- "Receber da máquina" (DESK-DNC-01), "Do Casillas CAM", Torno MCS 500 no Novo (não há modelo real no repositório) e tempo de máquina nos cartões (precisaria simular cada arquivo).
- Os nomes dos exemplos saem sem acento porque os arquivos não têm ("Furacao").

## Testes alterados
Nenhum.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
