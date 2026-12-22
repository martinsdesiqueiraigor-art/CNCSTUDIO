# Aparelho DNC: montagem de bancada (fatia A1)
Ficha: `docs/tarefas/DNC-CAIXA-01.md`. Fontes da placa: [guia da ESP32-S3-USB-OTG (Espressif)](https://docs.espressif.com/projects/esp-dev-kits/en/latest/esp32s3/esp32-s3-usb-otg/user_guide.html), consultado em 22/12.
Bancada = tudo ligado em cima da mesa, sem caixa e sem máquina. A caixa e a instalação são a fatia A5.

## Lista de peças
| # | Peça | Qtd | Observação |
|---|---|---|---|
| 1 | Placa Espressif **ESP32-S3-USB-OTG** | 1 | DigiKey (importação) ou Mercado Livre. Conferir que é a USB-OTG (tem entrada USB-A fêmea, tela e 4 botões), não a DevKitC-1. |
| 2 | Módulo conversor **MAX3232 com DB9 fêmea** (4 pinos: VCC, GND, TXD, RXD) | 1 | Usinainfo. Funciona com 3,3 V. |
| 3 | Fios jumper | 4 | Ponta conforme os pinos da placa e do módulo (fêmea-fêmea se os dois tiverem pinos macho). |
| 4 | Carregador USB 5 V, 1 A ou mais, saída **USB-A** | 1 | De celular serve. A placa espeta direto nele pelo conector USB_DEV (ver Alimentação). |
| 5 | Pendrive (FAT32) | 1 | Até 32 GB, formatado em FAT32 no PC. |
| 6 | Cabo micro-USB **de dados** | 1 | Só para gravar o firmware pelo PC (cabo só de carga não grava). |
| 7 | Pedaço de fio ou clipe | 1 | Jumper 2–3 no DB9 para o Testar cabo. |
| 8 | Cabo DB9 macho ↔ DB25 macho, blindado | 1 | Só para a máquina, depois da bancada. Pinagem na ficha (MCS). O Mach 9 ainda não tem pinagem. |

## Ligação MAX3232 ↔ placa
Desenho: [ligacao-bancada.png](ligacao-bancada.png).
| Módulo MAX3232 | Placa (conector de expansão) |
|---|---|
| VCC | 3V3 |
| GND | GND |
| TXD | GPIO47 (TX da placa) |
| RXD | GPIO48 (RX da placa) |
- GPIO47 e GPIO48 são pinos livres da placa (no guia: FREE, "Idle, can be customized"). 3V3 e GND: procurar a marca impressa ao lado do conector de expansão.
- Nunca ligar o VCC do módulo no 5 V: a placa trabalha em 3,3 V.
- O nome TXD/RXD do módulo muda de fabricante para fabricante. Se o Testar cabo falhar, trocar só os dois fios de GPIO47 e GPIO48 de lugar e testar de novo; isso não estraga nada.

## Alimentação (importante para o pendrive)
- A placa tem três conectores USB: **USB_HOST** (fêmea, onde vai o pendrive), **USB_DEV** (macho, que espeta no carregador) e o **micro-USB** (gravar e ver mensagens).
- Pelo guia, o micro-USB sozinho **não** alimenta o pendrive: só a placa e a tela. Para o pendrive funcionar, a placa precisa estar espetada no carregador pelo USB_DEV.
- **Chave da bateria em OFF** (a placa aceita bateria soldada atrás; aqui não vai bateria).
- O firmware liga a saída do pendrive (5 V, até 500 mA, com limitador de corrente). Isso é da fatia A2.
- Na bancada pode ficar o carregador no USB_DEV e o micro-USB no PC ao mesmo tempo.

## Gravar o firmware (quando a A2 tiver o arquivo)
O firmware sai como um arquivo `.bin` único, gravado no endereço 0x0. Sem instalar programa:
1. No PC, abrir no **Chrome** (ou Edge) a página [ESP Tool da Espressif](https://espressif.github.io/esptool-js/). Não funciona no Safari.
2. Ligar o micro-USB da placa no PC.
3. Na placa: segurar **Boot**, apertar e soltar **Reset**, soltar Boot (entra no modo de gravação).
4. Na página: Connect, escolher a porta da placa, velocidade 460800 (se falhar, 115200).
5. Na tabela Flash Address | File: endereço `0x0` e o arquivo `.bin`. Program.
6. No fim, apertar **Reset** na placa. A tela deve mostrar a versão do firmware.
- Se o Windows não mostrar a porta, falta o driver do chip USB-serial da placa (o nome do chip está no guia, na lista de componentes).
- Plano B, se a página não reconhecer: gravar pelo próprio USB_DEV ligado no PC (o chip tem USB próprio), com o mesmo passo Boot + Reset.

## Primeiro teste de bancada (com o firmware da A2)
1. Carregador no USB_DEV, chave da bateria em OFF. A tela acende.
2. Jumper entre os pinos 2 e 3 do DB9 do módulo. Menu › Testar cabo: deve dar "cabo OK".
3. Tirar o jumper: Testar cabo deve dar "sem retorno" (prova que o teste não passa sozinho).
4. Espetar o pendrive com 3 programas: a lista aparece na tela.
Só depois disso o cabo vai para a máquina (fatia A2, com a máquina).

## O que ainda não está confirmado
- Posição exata de 3V3 e GND no conector de expansão (o guia lista só os GPIOs livres): conferir na placa.
- Qual chip USB-serial a placa usa, para o driver do Windows.
- Se o módulo da Usinainfo tem TXD/RXD com o nome do lado da placa ou do lado do DB9 (por isso o passo de trocar os fios).
