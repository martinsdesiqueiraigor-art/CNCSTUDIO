# Ficha DESK-DNC-01: aba Máquina (DNC) no Code desktop
Tamanho: G (porta serial do Windows; envio de programa para a máquina) · Modelo: Opus
Base: origin/dev em bf8ba2a · Ramo: claude/desk-dnc-01
Objetivo: o .exe envia e recebe programas pela RS-232 (cabo USB-RS232), como o Code web já faz, na aba Máquina da imagem 06, sem internet.
Ler: @src/CncStudio.Web/MainView.Dnc.cs, @src/CncStudio.Web/wwwroot/dnc.js, @src/CncStudio.Core/Dnc/DncText.cs
Pode mexer: src/CncStudio.App (aba Máquina, pasta nova Dnc/), CncStudio.App.csproj (pacote System.IO.Ports 10.x, só no App), Core `Dnc/` (classe nova do ritmo de envio, com teste), teste novo `DeskDnc01Tests`
Não pode mexer: o Core existente de DNC (DncText, DncProfile, formato dos perfis), o web, arquivos protegidos
Testes autorizados a mudar: nenhum (só testes novos)
Referência aprovada: project files desk-telas-02/06-maquina-dnc.png

Pronto quando (o Igor no .exe, com o cabo):
1. Aba Máquina no topo: escolher a porta COM (lista do Windows, ex.: COM3) e o perfil (os mesmos campos do web; tudo vazio até ele preencher, nada suposto).
2. Enviar o programa do editor: prévia "como vai sair", barra N / total de linhas, a linha enviada marcada no editor, aviso quando a máquina pede pausa (XOFF) e Parar.
3. Receber: abre numa aba nova (nunca grava por cima), termina pelo % ou pelos segundos de silêncio do perfil.
4. Últimas transmissões (enviado/recebido/parado) na própria aba.

## Fatias
- **S1 Core: ritmo do envio.** `DncSendPacer` (sem E/S): recebe os bytes preparados (`DncText.Prepare`), o bloco e a velocidade do perfil; diz o próximo pedaço a escrever e quanto esperar; XON/XOFF entra pelos bytes que chegam da máquina; RTS/CTS pelo sinal. É a mesma regra do `dnc.js`, agora testável. Teste novo com uma "máquina" falsa (pausa, volta, parar no meio, linha enviada).
- **S2 Porta no App.** `Dnc/SerialDncPort` com `System.IO.Ports` (lista das portas, abrir com o perfil, enviar com o pacer, receber até % ou silêncio, parar). Pacote só no App (o Core continua sem NuGet). Teste na nuvem com um par de portas virtuais do Linux (socat): enviar o T1 de uma ponta e receber na outra, com XOFF/XON no meio.
- **S3 Aba Máquina.** Tela da imagem 06 (porta, perfil com Editar/Novo, Enviar com prévia, barra, aviso de pausa e Parar, Receber, últimas transmissões, "Ajuda do cabo" com a tabela que o Igor mandou: null modem DB9 2↔3, 3↔2, 5↔5). Perfis guardados no config.json com o mesmo JSON do web (`DncProfileJson`). Aba `Máquina` do topo deixa de ficar escondida.
- **S4 Fotos F1, suíte do Core (mexe no Core), Volta.**

## Riscos e o que não dá para testar aqui
- Máquina real, adaptador CH340/FTDI no Windows e o MCS 500: só o Igor, com o cabo. Velocidade, paridade e fluxo vêm do manual ou do parâmetro da máquina (o perfil não inventa valor).
- O acento no MCS real (pendência da DNC-01) continua aberto: o `DncText` já avisa e bloqueia o envio.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). Como mexe no Core, a suíte do Core uma vez antes do PR.
- Fotos só do F1, numa rodada no fim, 1280×720.
- Teste existente só muda se a ficha listar qual e por quê. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Volta em `docs/tarefas/DESK-DNC-01-volta.md`.
