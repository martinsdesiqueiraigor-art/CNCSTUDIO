# Volta DNC-CAIXA-01, fatias A1 (refeita) e A2: firmware base
Ficha: `docs/tarefas/DNC-CAIXA-01.md` (aprovada pelo Igor em 22/12; A2 autorizada com "Pode").

## O que mudou
**Decisões do Igor no meio (22/12):** tela de 1,3" pequena → placa **Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3** (escolhida no cartão); pastas pela tela (criar com teclado, abrir, escolher onde gravar o que chega). A ficha e a montagem foram atualizadas.

**A1 refeita para a P4** (`docs/hardware/dnc-caixa/montagem.md`, `ligacao-bancada.png`): lista de peças, MAX3232 em 3V3/GND/GPIO21/GPIO22 do conector de 40 pinos, pendrive na USB OTG com adaptador, gravação pelo navegador (esptool-js, arquivo único em 0x0).

**A2 núcleo** (`firmware/dnc-caixa/core/`): perfil e leitura do `casillas-dnc.json` (o mesmo JSON do Code), preparo do texto (nulos, %, cabeçalho Siemens, caracteres que travam com a linha), ritmo do envio (blocos, XON/XOFF, pausa longa), limpeza do que chega e fim da recepção pelo %. Tudo em fluxo: o programa nunca fica inteiro na memória, o que serve ao gotejamento.

**A2 placa** (`firmware/dnc-caixa/main/`):
- Pendrive na USB OTG montado em /usb (nunca formata).
- RS-232 na UART1 (GPIO21 TX, GPIO22 RX), com os ajustes do perfil.
- Enviar: analisa antes (linhas e problemas), envia com "linha N de M", mostra a pausa da máquina e quanto tempo dura, Parar.
- Receber: na pasta escolhida, termina pelo % ou pelo silêncio do perfil, grava `RECEBIDO_NNN.NC` (CR LF) e nunca por cima.
- Testar cabo com jumper 2–3 (mesmo texto do Code).
- Perfil: lê `casillas-dnc.json` da raiz, lista os perfis (incompleto aparece com o que falta e não deixa escolher) e guarda o escolhido na memória da placa (sobrevive a desligar).
- Registro `casillas-dnc-registro.txt` na raiz do pendrive, numerado (#1, #2…).
- Organizar pendrive (pedido do Igor, 22/12): renomear (teclado na tela), mover para outra pasta e apagar, sempre com confirmação; pasta só se apaga vazia; pasta não vai para dentro dela mesma.
- Lista como no Windows (Igor, 22/12): caminho no topo com toque, tamanho e data (data só se for de 2001 em diante; sem relógio na caixa, o recebido fica sem data), pesquisa (até 200 achados, 16 níveis de pasta), barra de rolar larga e botões de página. Fotos em `docs/hardware/dnc-caixa/telas-a2-4.png`.
- Telas básicas com toque (fotos `docs/hardware/dnc-caixa/telas-a2-1.png`, `-2.png` e `-3.png`, geradas no PC com o mesmo código de tela).

- Cadastro de perfil na tela (Igor, 22/12): lista, formulário em 3 abas, "a definir" em vermelho, grava casillas-dnc.json (arquivo novo e troca; arquivo corrompido ou de versão nova não é regravado). Perfil em uso editado passa a valer na hora. Fotos `telas-a2-5.png` e `telas-a2-6.png`.
- Code: `DncProfile.DripFeed` (Core) + campo Gotejamento e "Exportar para a caixa" na aba Máquina do web e do PC (adiantado da A4).

## Conferido
- Perfis: JSON gravado pela caixa lido pelo Core C# e o do Core lido pela caixa, iguais nos dois sentidos (acento, aspas, campos vazios, DripFeed). Testes C++ 37 ok. Core completo 2933 verde (1 teste novo: GotejamentoVaiNoJsonENaoTravaEnvio). Web e App compilam.
- Testes do núcleo no PC: 34 testes, 158 conferências, 0 falhas (os casos de `DncTests.cs` e `DeskDnc01Tests.cs`, mais fluxo de 20.000 linhas lido de 1 em 1 byte, pausa de 1 hora e erro de leitura).
- Comparação byte a byte com o Core C# (programa à parte, rodando o `DncText` de verdade): 1.440 casos (16 perfis × 12 textos × 5 nomes de arquivo), preparo, linhas, problemas, limpeza da recepção e fim pelo %: 0 diferenças.
- O JSON que o Code grava (`DncProfileJson.Serialize`, conferido rodando o Core) é lido pelo firmware.
- Firmware compila para a ESP32-P4 sem avisos (`-Werror` no código nosso), 975 KB; arquivo único `casillas-dnc-p4.bin`.

## Não deu para conferir (sem a placa)
- Exportar para a caixa no navegador e no .exe (só compilado, sem clicar).
- Nada roda na placa de verdade: tela, toque, pendrive, porta serial, gravação.
- Se a USB OTG da placa alimenta o pendrive (plano B: hub com fonte).
- Posição física dos pinos no conector (seguir a serigrafia).
- Máquina real (MCS): ajustes 8N1 ou 7E2 do parâmetro, cabo DB25.

## Decisões e desvios
- **RTS/CTS não:** o módulo MAX3232 só tem TX e RX. Perfil com RTS/CTS mostra o problema e não envia.
- **RECEBIDO_001.NC em vez de data e hora:** a placa não tem relógio com bateria.
- **Byte que não é UTF-8** (arquivo salvo em Latin-1) aparece como 0xNN na mensagem; o Code mostra "�". A regra (trava e mostra a linha) é a mesma.
- **Placa revisão 3:** o firmware pede o chip P4 v3.x (o das placas vendidas hoje). Placa antiga (v1.3) não liga com ele.

## Testes alterados
Nenhum.

## Pendências
- Módulo de relógio (RTC) para dar data ao que a caixa grava: decisão do Igor.
- Igor: o Mach 9 (pinagem e parâmetros) e os capítulos 15 e 16 do MCS.
- A3 (acabamento da tela) começa por imagem de referência aprovada; A4 (Exportar perfil e campo Gotejamento no Code); A4b (gotejamento com a máquina); A5 (caixa).
