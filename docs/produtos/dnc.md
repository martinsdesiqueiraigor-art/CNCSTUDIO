# DNC (enviar e receber programas)

**O que é:** manda o programa aberto para a máquina e recebe programas dela pela porta RS-232, com adaptador USB-RS232.
**Onde roda:** aba Máquina no Code web (Chrome ou Edge no PC, Chrome no Android 148 ou mais novo) e no Code desktop.

## Pronto
- Perfil por máquina: velocidade, bits, paridade, fluxo (XON/XOFF ou RTS/CTS) e fim de linha. Os campos nascem vazios e travam o envio até preencher.
- "Como vai sair": mostra o programa preparado antes de enviar e aponta a linha com caractere que não passa.
- Envio com progresso, pausa pedida pela máquina e Parar. A linha em envio fica marcada no editor.
- Recepção até o `%` final ou por silêncio, sem gravar por cima do programa aberto.
- Teste do cabo com os pinos 2 e 3 ligados, e registro das últimas transmissões.

## Limites
- Sem iPhone e sem Firefox: esses navegadores não têm porta serial.
- Não envia programa maior que a memória do comando aos poucos (gotejamento).
- Letra com acento trava o envio.

## Falta conferir
- Máquina real (MCS, Fanuc, Siemens) com cabo e adaptador. Até agora só porta simulada.
- Como o MCS transmite acento no nome do ciclo (ex.: FURAÇÃO).

## Próximos passos
**Caixa DNC** (`docs/tarefas/DNC-CAIXA-01.md`): aparelho que recebe sem fio e por USB e entrega pela RS-232. É só ficha, sem código, e começa depois do teste nas máquinas.

## Código
Core `src/CncStudio.Core/Dnc/`; web `MainView.Dnc.cs` e `wwwroot/dnc.js`; desktop `src/CncStudio.App/Dnc/`. Fichas: DNC-01 e DESK-DNC-01.
