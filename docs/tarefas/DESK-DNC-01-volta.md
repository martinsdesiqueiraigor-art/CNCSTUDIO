# Volta DESK-DNC-01: aba Máquina (DNC) no Code desktop

Base: `origin/dev` em bf8ba2a · Ramo: `claude/desk-dnc-01`. Ficha aprovada pelo Igor em 20/12 ("Aprovar e começar"). Referência: imagem 06 (`desk-telas-02/06-maquina-dnc.png`).

## O que mudou, por fatia
- **S1 Core** (`Core/Dnc/DncSendPacer.cs`):
  - É o ritmo do envio, sem E/S, com a mesma regra do `dnc.js` do web: blocos do tamanho do perfil, no máximo um bloco na fila do adaptador, XON/XOFF pelos bytes que chegam (DC1 retoma, DC3 pausa) e RTS/CTS pelo sinal.
  - Aviso de pausa longa depois dos segundos do perfil, Parar, e linhas já entregues para marcar o editor.
  - O tempo vem de fora, então o teste roda sem relógio.
  - Teste novo: `DeskDnc01Tests` (8 casos, com uma "máquina" falsa).
  - O Core de DNC que já existia (`DncText`, `DncProfile`, formato dos perfis) não mudou.
- **S2 Porta** (`App/Dnc/SerialDncPort.cs`):
  - Pacote `System.IO.Ports` 10.0.16, só no App. O Core continua sem NuGet. Entrou também na lista de licenças.
  - Lista as portas, abre com o perfil, envia com o pacer, recebe até o % que fecha ou os segundos de silêncio, para no meio e testa o cabo (jumper 2–3, como no web).
  - Liga o DTR quando a porta tem esse fio.
- **S3 Aba Máquina** (`App/Dnc/DncPanel.cs`, `MainWindow.Dnc.cs`):
  - A aba Máquina do topo deixou de ficar escondida. O painel abre no lugar do gráfico, com o programa à esquerda, como o Setup. Editar, Dividida e Simular voltam ao gráfico.
  - Os cartões ① ② ③ da imagem 06:
    - ① Porta e perfil: porta, Trocar porta, Testar cabo, perfil com Editar e + Novo, resumo do perfil. Os campos são os do web, vazios até preencher, com a dica "conferir no manual".
    - ② Enviar: arquivo e linhas, selo "pronto para enviar" ou os problemas do `DncText`, "Como vai sair", barra N / total, selo de pausa XOFF e pausa longa, Enviar e Parar. A linha em envio fica marcada no editor, e o editor fica só leitura durante o envio.
    - ③ Receber: o recebido abre numa aba nova e nunca grava por cima. Durante a recepção, o mesmo botão vira "Parar a recepção". Abaixo ficam as últimas transmissões (enviado, recebido, parado).
  - "Ajuda do cabo" com o null modem DB9 (2↔3, 3↔2, 5↔5), o MCS antigo DB25 (2↔2, 3↔3, 5↔7) e o driver do adaptador.
  - Perfis guardados no config.json com o mesmo JSON do web (`DncProfiles`, `DncSelected`, `DncPort`, `DncLog`).
  - Sair da aba durante uma transmissão não deixa: aparece a mensagem "Parar antes de sair".

## Conferido (Linux, par de portas virtuais com socat; fotos 1280×720 em project files `desk-dnc-01/fotos/`)
- **Porta sem tela:**
  - T1 enviado a 115200 com XOFF no meio: chegaram 3630 de 3630 bytes, iguais.
  - Recebido de volta: igual ao T1.nc.
  - Parar no meio: chegaram 928 de 3620 bytes e o resultado foi "parado".
- **Tela com o F1:**
  - Sem perfil e sem porta (foto 1). + Novo abre os campos vazios (foto 2). Perfil completo mostra o resumo (foto 3).
  - Envio com XOFF a 30%: a barra parou em 1931/6333 com "máquina pediu pausa" (foto 4), e "máquina parada há muito tempo" depois de 3 s (foto 5).
  - Depois do XON chegaram 104.798 de 104.798 bytes, iguais, e o editor voltou a aceitar digitação (foto 6).
  - A máquina mandou o T1 e o programa abriu na aba recebido_HHMM.nc, com 203 linhas (foto 7).
  - Parar no meio (foto 8). Últimas transmissões: parado linha 459 de 6333, recebido 202 linhas, enviado 6.333 linhas (foto 9).
  - Dividida volta ao gráfico.
- **Suíte do Core uma vez:** 2861 ok, 2 pulados.

## Não deu para conferir
- O .exe no Windows com o cabo USB-RS232 de verdade: lista COM3/COM4, driver CH340/FTDI, DTR e RTS/CTS em porta real.
- A máquina real (MCS 500, Fanuc): velocidade, paridade e fluxo vêm do manual ou do parâmetro.
- O acento no MCS real, pendência da DNC-01: o `DncText` já avisa e trava o envio.

## Testes alterados
Nenhum. Só o teste novo `DeskDnc01Tests`.

## Decisões pendentes
- Nenhuma nova. O teste na máquina com o cabo fica com o Igor.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dw2AaydiHjoGoCmMU9
