# DNC (enviar e receber programas)

**O que é:** manda o programa aberto para a máquina e recebe programas dela pela porta RS-232, com adaptador USB-RS232.
**Onde roda:** aba Máquina no Code web (Chrome ou Edge no PC, Chrome no Android 148 ou mais novo) e no Code desktop.

## Pronto
- Perfil por máquina: velocidade, bits, paridade, fluxo (XON/XOFF ou RTS/CTS) e fim de linha. Os campos nascem vazios e travam o envio até preencher.
- "Como vai sair": mostra o programa preparado antes de enviar e aponta a linha com caractere que não passa.
- Envio com progresso, pausa pedida pela máquina e Parar. A linha em envio fica marcada no editor.
- Recepção até o `%` final ou por silêncio, sem gravar por cima do programa aberto.
- **Exportar para a caixa:** grava os perfis em `casillas-dnc.json`, o arquivo que o aparelho lê do pendrive. O perfil tem o campo Gotejamento (sim ou não), que por enquanto só informa.
- Teste do cabo com os pinos 2 e 3 ligados, e registro das últimas transmissões.

## Limites
- Sem iPhone e sem Firefox: esses navegadores não têm porta serial.
- Não envia programa maior que a memória do comando aos poucos (gotejamento).
- Letra com acento trava o envio.

## Falta conferir
- Máquina real (MCS, Fanuc, Siemens) com cabo e adaptador. Até agora só porta simulada.
- Como o MCS transmite acento no nome do ciclo (ex.: FURAÇÃO).

- Exportar para a caixa no `.exe` (na web, o arquivo baixa).

## Caixa DNC (aparelho)
Fica na máquina: lê os programas de um pendrive e envia pela RS-232; também recebe e grava no pendrive. Sem Wi-Fi na primeira versão. Placa Waveshare ESP32-P4 com tela de toque de 4,3".
- **Feito:** lista de peças e montagem (`docs/hardware/dnc-caixa/montagem.md`) e o firmware base (`firmware/dnc-caixa/`): enviar, receber, testar cabo, perfis, pastas, pesquisa, renomear, mover e apagar.
- **Nunca rodou na placa real.** O firmware compila e as regras de envio foram comparadas com as do Code no PC.
- **Falta confirmar:** se a porta USB da placa alimenta o pendrive e a posição dos pinos no conector.
- **Limites:** sem RTS/CTS; sem relógio, o recebido sai como `RECEBIDO_001.NC`.

## Próximos passos
Da ficha `docs/tarefas/DNC-CAIXA-01.md`: teste de bancada com a placa, acabamento da tela (A3), gotejamento com a máquina (A4b) e a caixa (A5).

## Código
Core `src/CncStudio.Core/Dnc/`; web `MainView.Dnc.cs` e `wwwroot/dnc.js`; desktop `src/CncStudio.App/Dnc/`. Aparelho: `firmware/dnc-caixa/`, fora da solução e do CI. Fichas: DNC-01, DESK-DNC-01 e DNC-CAIXA-01.
