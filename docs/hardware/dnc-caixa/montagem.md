# Aparelho DNC: montagem de bancada (fatia A1, placa ESP32-P4)
Ficha: `docs/tarefas/DNC-CAIXA-01.md`. Placa escolhida pelo Igor em 22/12: **Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3**.
Fontes: [página do produto](https://www.waveshare.com/esp32-p4-wifi6-touch-lcd-4.3.htm), [documentação](https://docs.waveshare.com/ESP32-P4-WIFI6-Touch-LCD-4.3) e o pacote de suporte da placa (BSP `waveshare/esp32_p4_wifi6_touch_lcd_4_3` 1.0.1), consultados em 22/12.
Bancada = tudo ligado em cima da mesa, sem caixa e sem máquina. A caixa e a instalação são a fatia A5.

## Lista de peças
| # | Peça | Qtd | Observação |
|---|---|---|---|
| 1 | Placa **Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3** | 1 | Waveshare (US$ 35 a 44 + importação). Não achei à venda no Brasil em 22/12. O firmware pede o chip **revisão 3** (as placas vendidas hoje); a página de gravação mostra a revisão. |
| 2 | Módulo conversor **MAX3232 com DB9 fêmea** (4 pinos: VCC, GND, TXD, RXD) | 1 | Usinainfo. Funciona com 3,3 V. |
| 3 | Fios jumper fêmea-fêmea | 4 | O conector de 40 pinos da placa e o módulo têm pinos macho. |
| 4 | Fonte USB-C 5 V, 2 A | 1 | Liga na USB-C marcada **USB TO UART** (alimenta e grava). |
| 5 | Adaptador OTG: USB-C macho ↔ USB-A fêmea | 1 | Na USB-C marcada **USB OTG**, para o pendrive. |
| 6 | Pendrive (FAT32) | 1 | Até 32 GB, formatado em FAT32 no PC. |
| 7 | Cabo USB-C de dados | 1 | Para gravar o firmware pelo PC (cabo só de carga não grava). |
| 8 | Pedaço de fio ou clipe | 1 | Jumper 2–3 no DB9 para o Testar cabo. |
| 9 | Cabo DB9 macho ↔ DB25 macho, blindado | 1 | Só para a máquina, depois da bancada. Pinagem do MCS na ficha. O Mach 9 ainda não tem pinagem. |
| 10 | Hub USB com fonte própria (só se precisar) | 0–1 | Se a USB OTG não alimentar o pendrive (ver Alimentação). |

## Ligação MAX3232 ↔ placa (conector de 40 pinos)
Desenho: [ligacao-bancada.png](ligacao-bancada.png).
| Módulo MAX3232 | Placa |
|---|---|
| VCC | 3V3 |
| GND | GND |
| TXD | GPIO21 (TX da placa) |
| RXD | GPIO22 (RX da placa) |
- GPIO21 e GPIO22 não são usados por nada da placa (conferido no esquema e no pacote de suporte: tela, toque, áudio, cartão e Wi-Fi usam outros pinos).
- Use os nomes impressos ao lado do conector (3V3, GND, 21, 22). A documentação lista os números dos pinos, mas não confio nela para a posição física.
- Nunca ligar o VCC do módulo no 5 V (o conector também tem 5 V).
- O nome TXD/RXD do módulo muda de fabricante para fabricante. Se o Testar cabo disser "Nada voltou", troque só os fios de GPIO21 e GPIO22 e teste de novo; isso não estraga nada.

## Alimentação
- A placa liga pela USB-C **USB TO UART** (fonte de 5 V ou o PC).
- O pendrive vai na USB-C **USB OTG** com o adaptador. O firmware liga essa porta como "host".
- **Não confirmado:** se essa porta fornece 5 V ao pendrive. O pacote de suporte da placa diz que ela não tem chave de energia para a USB, e a documentação não fala disso. Se a tela disser "Espete o pendrive" com ele espetado, use um hub USB com fonte própria entre o adaptador e o pendrive.

## Gravar o firmware
O firmware sai como um arquivo único `casillas-dnc-p4.bin`, gravado no endereço 0x0. Sem instalar programa:
1. No PC, abrir no **Chrome** (ou Edge) a página [ESP Tool da Espressif](https://espressif.github.io/esptool-js/). Não funciona no Safari.
2. Ligar a USB-C **USB TO UART** da placa no PC com o cabo de dados.
3. Na página: Connect e escolher a porta da placa. Ela mostra o chip (ESP32-P4) e a revisão; precisa ser v3.x.
4. Velocidade 460800 (se falhar, 115200). Se não conectar: segurar **BOOT**, apertar e soltar **RESET**, soltar BOOT e tentar de novo.
5. Na tabela Flash Address | File: endereço `0x0` e o arquivo `casillas-dnc-p4.bin`. Program.
6. No fim, apertar **RESET**. A tela mostra "Casillas DNC".

## Primeiro teste de bancada
1. Fonte na USB TO UART. A tela mostra "Casillas DNC" e "Espete o pendrive".
2. Pendrive com o adaptador na USB OTG: a tela muda para "Pendrive pronto".
3. Testar cabo, com jumper entre os pinos 2 e 3 do DB9 do módulo: deve dar "Cabo OK".
4. Tirar o jumper e testar de novo: deve dar "Nada voltou" (prova que o teste não passa sozinho).
5. No PC, gravar no pendrive o `casillas-dnc.json` (Exportar perfil do Code, fatia A4; até lá eu monto o arquivo com os ajustes que você confirmar no parâmetro da máquina: 8N1 ou 7E2) e alguns programas em pastas. Perfil da máquina › tocar no perfil. Enviar programa: a lista mostra as pastas e os programas.
Só depois disso o cabo vai para a máquina.

## O que ainda não está confirmado
- Se a USB OTG alimenta o pendrive (plano B: hub com fonte).
- A posição física de 3V3, GND, 21 e 22 no conector (seguir a serigrafia).
- Se o módulo da Usinainfo tem TXD/RXD com o nome do lado da placa ou do DB9 (por isso o passo de trocar os fios).
