# Code desktop (Windows)

**O que é:** o Casillas Code instalado no PC. Junta o editor e simulador com o CAM, o Assist, o Macro e o Otimizador.
**Onde baixar:** https://casillas.com.br/baixar/. Cada merge na `main` publica o instalador numa Release do GitHub (`code-v<versão>`). Versão atual: 1.3.0.
**Atualizado em** 31/12/2026, até o PR 416.
O simulador entende os mesmos comandos da web: ver [code-web.md](code-web.md).

## Pronto
- **Funciona sem internet.** A licença pede uma confirmação a cada 7 dias.
- **Início:** programa novo de fresa ou torno, recentes, exemplos, comparar, arrastar arquivo.
- **Editor em abas**, com faixa de ferramentas no Editar e na Dividida, marcas de erro e aviso, busca, renumeração com prévia e foco (F11).
- **Simulação 2D e 3D** na placa de vídeo, pelo tempo de máquina. Sem placa compatível, o desenho passa para a CPU.
- **Conferência do percurso:** ao abrir ou mudar o programa, sem esperar o play. G00 no material entra em Erros, também com a peça girada no 4º eixo. A linha PERCURSO diz o que foi conferido e o que não foi, com o motivo. Bruto sem posição no programa vira aviso, não erro.
- **Painel Posição** ao vivo com a ferramenta. No torno, mostra a rotação no diâmetro atual e o avanço em mm/rot; no G96, também a velocidade de corte. Arrasta pelo título, aumenta pelo canto e volta onde ficou.
- **Botões da vista dentro do gráfico,** com cubo de vistas no 3D. Setup e Estatísticas no cabeçalho.
- **Trajetória** completa ou acompanhando a usinagem.
- **Setup de Usinagem ao lado do programa:** bruto, fixação, posição e ferramentas, com a faixa Conferência e "Gravar no programa". Na fresa, o T sem dados ganha "Do armário…".
- **Várias fixações com M00 (fresa):** o play para no M00, diz como virar a peça e continua com o que já foi usinado. O giro vem da linha de comentário que o CAM grava; sem ela, o Code avisa que dali em diante a simulação não vale. Morsa, calços, batente e o giro na mão não são conferidos.
- **4º eixo e zeros por lado:** o centro do giro e os zeros G5x vêm das linhas que o CAM grava no programa; sem elas, do perfil da máquina.
- **Diâmetro da fresa:** vem do programa, do Setup ou do CAM, nunca do número do banco. Um aviso lista os T sem Ø, que usam 10 mm.
- **Ciclos do torno Fanuc** (a gaveta abre também na tela Editar), estatísticas por ferramenta e por operação, folha de setup e comparar.
- **Máquina:** ver [dnc.md](dnc.md).
- **Ajuda (?)** com atalhos, códigos do controle e ciclos; F1 explica o código no cursor.
- **Config.** em página, com exportar e importar para outro PC. Tema escuro, claro e CMYK.
- **Conta e teste de 30 dias**, a mesma da web: 2 aparelhos no total. Vencido, abre só para leitura.
- **Configuração protegida:** cópia da última abertura boa e aviso se o arquivo estragar.
- **Registro de erros** no PC, com relatório para enviar ao suporte.

## O que muda em relação à web
| Só no desktop | Só na web |
|---|---|
| CAM completo, Assist, STEP, arquivos direto do disco, uso sem internet | Academy, Loja, uso no celular, CAM rápido |

## Limites
- O programa não é assinado: o SmartScreen do Windows avisa na instalação.
- O Comparar ainda abre em janela separada.
- O CAM usa cores próprias (grafite), diferentes do azul do Code.

## Falta conferir no Windows
- Conta real: criar, confirmar, código de licença e uso offline.
- 3D: alta definição, cotas, play e pausa, ponta da pastilha da T1.
- Janelas de abrir e salvar, mouse e teclado, janela voltando no lugar.
- Macro em Siemens.
- DNC com cabo e os roteiros da F1 e da T1 (`docs/testes/`).

## Próximos passos
Nenhuma ficha aprovada. A ordem das fichas DESK está em `docs/tarefas/DESK-NOVO-01.md`.

## Código
`src/CncStudio.App` (Avalonia), `src/CncStudio.Step` (STEP com OpenCASCADE) e `src/CncStudio.Core`. Versão em `Directory.Build.props`; novidades em `docs/novidades-desktop.md`. Configurações do usuário em `%APPDATA%\CncStudio\config.json`; com duas janelas abertas, cada uma grava só o que mudou nela.
