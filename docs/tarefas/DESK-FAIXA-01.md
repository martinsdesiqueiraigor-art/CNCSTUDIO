# Ficha DESK-FAIXA-01: faixa de ferramentas por aba e Ajuda no Code desktop
Tamanho: M (fatias S1, S2, S4 a S7 só de tela) + S3 e S4-Core em separado por mexerem em config e Core · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 7b84dea · Ramo: `ajuste-DESK-FAIXA-01` (na nuvem: `claude/<tópico>`) · Pasta: `C:\Projetos\_worktrees\DESK-FAIXA-01`
Objetivo: levar ao Code desktop as boas ideias dos protótipos do Igor (21/12): uma faixa de ferramentas que muda com a aba, em grupos com rótulo e sem botão repetido, mais uma Ajuda enxuta só com o que existe de verdade.
Ler: @src/CncStudio.App/MainWindow.axaml · @src/CncStudio.App/Graphics/GraphicsPanel.axaml · @docs/tarefas/DESK-TEMA-01-volta.md
Pode mexer: `src/CncStudio.App/` (MainWindow*, Graphics/GraphicsPanel*, Settings/AppSettings.cs só na S3, Help/ novo), `src/CncStudio.Core/Editing/GCodeHelp*.cs` só na S4 (leitura da lista), `tests/CncStudio.Core.Tests/` (teste novo da S4).
Não pode mexer: `PlatformModules.cs` (protegido), a coluna de módulos, CAM, simulação do Core, web.
Testes autorizados a mudar: nenhum.

## O que já existe no desktop (não refazer)
Conferido no `dev` (7b84dea):
- Linha do tempo da simulação com o trecho de cada ferramenta na cor dela, T1/T2… clicáveis, ⇤T e T⇥, balão "linha · T · m:ss" (DESK-SIM-01).
- Cartão flutuante "POSIÇÃO · linha N" sobre o gráfico, que recolhe e é lembrado (`CodePanelOpen`).
- Ctrl+G ir para linha, Ctrl+F, Ctrl+H, F3, F4 recolhe o editor, F9 ciclos, Esc fecha a gaveta.
- Cabeçalho fixo de 56 px (marca, abas, máquina, conta), igual em todas as abas.
- Modo de tela (Editar, Dividida, Simular) e velocidade do play lembrados no `config.json`.
- Erros/Avisos abrem o cartão com "Como corrigir" (DESK-AVISOS-01).

## O que fica de fora de propósito
- "Validar Sintaxe": a análise já é ao vivo; o chip "sem problemas / N avisos" faz esse papel. Um botão de validar daria a ideia de que sem clicar não confere.
- Iniciar/Pausar/Passo na faixa de cima: ficam só na linha do tempo embaixo (seriam botões repetidos).
- Aba ativa em laranja: nas telas aprovadas a aba ativa é azul (azul = seleção, laranja = ação).
- Manual em PDF, vídeos da Academy, Consultor IA offline, "Banco de Dados 2026", alarmes Fanuc de exemplo, "Licença Vitalícia", "Conectado" fixo no rodapé, "Notas", "Formatar", 3D fotorrealista: não existem ou foram inventados pela IA do protótipo. Alarme com texto errado é pior que nenhum.

## Fatias

### S0 Imagens de referência (sem código)
Três imagens 1280×720 com o F1, feitas a partir de `desk-telas-02/fonte`: Editar, Dividida e Simular com a faixa nova; mais a página Ajuda. O Igor aprova antes da S1.
**Conferir:** o Igor diz "aprovo" (ou o que mudar) nas imagens.

### S1 Faixa de ferramentas por aba
Uma faixa de 40 px logo abaixo do topo, com grupos e o rótulo pequeno à esquerda de cada grupo (EDIÇÃO, PROGRAMA, VISTA, INSPEÇÃO). Ela **substitui** a segunda linha da barra do editor e a barra de cima do gráfico, então o código e o gráfico ficam com a mesma altura de hoje (quem quiser mais altura usa o F11 Foco da S2). Imagens aprovadas: `desk-faixa-01/referencia/` (1 a 3).

| Aba | Grupos (da esquerda para a direita) | À direita |
|---|---|---|
| Editar | **Edição**: Buscar, Substituir, Ir para linha, Desfazer, Refazer · **Programa**: ◂T, T▸, Ciclo, Funções NC (renumerar e outros) · **Ver**: A−, A+, Explicar | |
| Dividida | **Edição**: Buscar, Desfazer, Refazer (só ícone) · **Programa**: ◂T, T▸ (só ícone), Ciclo · **Vista**: 2D/3D, Topo/Frente/Lado/Iso, Ajustar · **Inspeção**: Medir, Cotas, Cores | Setup ▾, Estatísticas, ⋯ (Substituir, Ir para linha, Funções NC, fonte, Explicar) |
| Simular | **Vista**: 2D/3D, Topo/Frente/Lado/Iso, Ajustar · **Inspeção**: Medir, Cotas, Cores, HD | Setup ▾, Estatísticas |
| Arquivo, Config., Máquina | sem faixa (já são páginas) | |

- Cada comando aparece **uma vez** por tela. O "⋯ Mais" do editor fica só com o que não coube.
- Em 1280 px, o que não couber vai para "⋯ Mais" no fim da faixa; nada é cortado.
- Dica de cada botão com o atalho, como hoje.
- A linha de cima do editor fica com as abas dos programas e o chip do controle (Fanuc). O transporte (play etc.) fica na linha do tempo.

**Conferir no .exe:** (1) Em Editar, Dividida e Simular, nenhum botão aparece duas vezes. (2) Em 1280×720 tudo cabe ou está no "⋯ Mais". (3) Cada botão faz o mesmo que fazia antes (tabela de/para na Volta).

### S2 Rodapé que responde ao clique e modo Foco
- Rodapé (imagens 1 a 3): à esquerda, máquina, controle, blocos, ferramentas e tempo, só como texto, porque a máquina já se troca no topo e o controle no chip do editor (sem botão repetido). À direita, botões discretos: "↧ Ln, Col" abre Ir para linha; "📁 F1.nc" abre a pasta do arquivo; o selo da licença abre Conta (já abre). Erros e avisos continuam nas pílulas do pé do editor.
- **F11 Foco**: esconde topo, coluna de módulos e rodapé; F11 ou Esc volta. Para quem quer o máximo de código em 1280×720.
- A lista de problemas embaixo do editor continua recolhível ("▸ abrir") e passa a ser lembrada (S3).

**Conferir no .exe:** cada item do rodapé abre o que diz; F11 entra e sai do Foco; com a gaveta de ciclos aberta, Esc fecha a gaveta primeiro.

### S3 Layout lembrado ao reabrir (PR próprio: mexe no `config.json`)
Campos novos e opcionais (ausente = como hoje): tamanho, posição e maximizado da janela; largura do editor em Dividida e em Simular; 2D/3D e vista do gráfico; lista de problemas aberta ou fechada.
**Conferir no .exe:** mudar tudo isso, fechar, abrir: volta igual. Apagar o `config.json`: abre como hoje. Segundo monitor desligado: a janela não abre fora da tela.

### S4 Ajuda: botão "?" no topo
Botão "?" ao lado do círculo da conta (não é mais uma aba grande). Abre uma página no lugar do conteúdo, como o Arquivo, com busca no alto e a lista à esquerda:
- **Atalhos**: tabela única no código (a mesma que a S7 usa), em grupos Editor, Simulação, Janela.
- **Códigos G/M**: os textos que já existem em `GCodeHelp` (os mesmos do "Explicar"), do controle e da máquina atuais, com filtro ("G71"). Core ganha só um método que lista o que já está nos dicionários, com teste novo.
- **Ciclos**: abre a gaveta de ciclos (F9). Fora de torno Fanuc mostra a mesma frase da gaveta.
- **Sobre e licença**: versão, licenças de terceiros, conta (o que hoje fica em Config. › Sobre; Config. mantém um atalho para cá).
- **Suporte**: casillas.usinagem.br@gmail.com com "Copiar e-mail" e "Escrever e-mail", e "Abrir pasta de registros de erro".
- Busca no alto acha em Atalhos e Códigos ao mesmo tempo.
- Imagens aprovadas: `desk-faixa-01/referencia/` (4 e 5).
- Os textos do `GCodeHelp` dizem "CncStudio" (nome interno) em "Não suportado pelo CncStudio" e no aviso de não desenhado; na tela passam a dizer "Casillas Code". Se algum teste conferir esse texto, parar e perguntar.

**Conferir no .exe:** "?" abre a Ajuda; buscar "G71" no torno Fanuc mostra o texto do G71; trocar para Siemens muda a lista; "Abrir pasta de registros" abre a pasta; "Escrever e-mail" abre o programa de e-mail.

### S5 F1 sobre um código
F1 no editor: se o cursor está num G, M ou endereço, a Ajuda abre em Códigos já filtrada nele; numa linha de ciclo de torno Fanuc (G70 a G76), abre a gaveta de ciclos nele; sem código sob o cursor, abre em Atalhos.
**Conferir no .exe:** F1 em `G02`, em `M08`, na linha do G71 do T1 e numa linha vazia.

### S6 (retirada)
O Igor decidiu em 21/12: nenhum módulo sai da coluna da esquerda. A coluna fica como está.

### S7 Atalhos da simulação
F5 play/pausa · F6 passo à frente · Shift+F6 passo atrás · F8 próxima ferramenta · Shift+F8 ferramenta anterior. Funcionam com o foco no editor (teclas F não escrevem no código). Entram na tabela da Ajuda.
**Conferir no .exe:** cada atalho com o cursor no editor e com o clique no gráfico.

### S8 Config. como página (imagem 6)
A janela "Configurações" vira uma página no lugar do conteúdo, como a Ajuda: categorias à esquerda, a página no centro, um cartão "Máquina deste computador" à direita e busca no alto. Só configurações que **já existem** no desktop:
- **Máquina**: limites de curso (aviso, X/Y/Z mínimo e máximo).
- **Programa**: números sem ponto no Fanuc (X10 = 10 mm ou 0,010 mm).
- **Aparência**: tema escuro ou claro, CMYK.
- **Editor**: tamanho da fonte, Explicar ao parar o mouse.
- **Simulação**: velocidade padrão do play, HD, meia seção. O G00 e a rotação máxima do G96 (tempo estimado) ficam em Máquina.
- **Ferramentas e zeros ↗**, **DNC ↗**, **Conta e licença ↗**: atalhos que abrem o Setup, a aba Máquina e a Conta (sem copiar os campos).
- Cartão à direita: máquina (automático/fresa/torno), controle, limites, G00, rotação máxima, números sem ponto. Só leitura; muda pelos campos.
- **Exportar e importar configurações (.json)**: arquivo no computador, sem internet; leva máquina, programa, aparência, editor e simulação; não leva conta, licença, recentes nem bancos de ferramentas. Ao importar, mostra o que vai mudar e pede confirmação. É formato de arquivo novo: teste do ler e gravar (ida e volta) e de arquivo com campo faltando (fica como está). Em PR próprio, como a S3.
- Nada de sincronizar na nuvem, autocompletar, salvar automático, "Modo avançado" ou perfis com nome (o Igor tirou os perfis em 20/12).
- Salvar e Cancelar embaixo à direita, como hoje. Sobre sai daqui e vai para a Ajuda (S4).

**Conferir no .exe:** Config. abre a página; buscar "G00" leva ao campo; mudar o tema e salvar vale na hora; exportar num PC, importar no mesmo PC depois de mudar valores: volta igual; importar um arquivo de outro programa dá aviso e não muda nada.

## Pronto quando (o Igor no .exe)
1. Em 1280×720, Editar, Dividida e Simular mostram uma faixa só, sem botão repetido, e o código tem mais linhas visíveis que hoje.
2. "?" abre a Ajuda com Atalhos, Códigos G/M do controle atual, Ciclos, Sobre e Suporte; F1 num código abre a ajuda dele.
3. Rodapé clicável e F11 Foco funcionam; fechar e abrir volta no mesmo layout.
4. Config. é uma página com busca e o cartão da máquina; exportar e importar o .json funciona.

## Decisões já tomadas
- Telas aprovadas em `desk-telas-02/` valem: azul-escuro, abas grandes no topo, aba ativa azul, módulos na coluna da esquerda, editor sempre visível.
- Nada inventado na Ajuda: só texto que já existe no Core ou no app.
- Nenhum módulo sai da coluna da esquerda (Igor, 21/12).

## Decisões para o Igor (com a recomendação)
- S7: atalhos F5/F6/F8 (recomendado) ou outros que ele já usa em outro programa.
- Ordem: S0 → S1 → S2 → S4 → S5 → S7 → S8 (página); S3 e o exportar/importar da S8 em PR próprio.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). Fatia só de tela: só os testes da área; a suíte do Core fica para a Prévia do `dev`. A S4 mexe no Core: a suíte do Core uma vez antes do PR, com o teste mestre (8 G-codes).
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Fotos só do F1, 1280×720, uma rodada no fim.
- Volta em `docs/tarefas/DESK-FAIXA-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir (.exe, mouse e teclado reais, 3D), testes alterados, decisões pendentes.
