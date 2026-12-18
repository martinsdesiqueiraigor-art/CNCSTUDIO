# Volta LICENCA-FIX-01

Ficha aprovada pelo Igor em 18/12 (06:03). Base: dev f20dca9. Ramo `claude/licenca-fix-01`.

## Por fatia
- **S1 (A1)**: `GraphicsPanel.GoToMove` (barra, Anterior, passe anterior, marcas de ferramenta, ir para a linha, G00 no material) passa por `LicenseGate.CheckThrottled` (aviso no máximo 1 a cada 3 s); sem acesso a barra volta para onde estava. O alvo adiado (`_deferredTarget`) e o play que já estava rodando também respeitam. Editar o programa ou mudar o bruto no só leitura volta ao bruto em vez de simular até o fim.
- **S2 (A2, A4)**: `SessionGeneration` (Core) no `AccountService`: sair ou entrar avança o número; uma conferência que começou antes descarta o resultado (não grava `situacao.bin`, não muda o estado). `AccountApi.SignOutAsync` aceita logout sem internet depois de liberar a vaga.
- **S3 (A8)**: `ErrorBurstFilter` só renova o tempo quando mostra o aviso.
- **S4 (A5, A6, A7, A9, A10)**: `SessionVault.Write` cria o `.tmp` já com modo 600 fora do Windows (e apaga sobra antiga); `Clear` apaga os `.tmp`; `LastEmail` aceita arquivo bloqueado; aviso de erro sem janela dona só solta a trava ao fechar; erro fora da linha da tela pede a cópia do programa à linha da tela (espera até 2 s, nunca trava).
- **A3** (401/403 apaga a sessão): mantido, é a regra combinada.

## Conferido
- Suíte do Core: 2820 passaram, 2 ignorados (os de sempre), 0 falhas. Inclui o teste mestre `CamJobGoldenTests`.
- Testes novos (`LicencaFix01Tests`): conferência velha depois de sair; erro a cada 2 s aparece em 0, 6 e 12 s (falhava antes da S3).
- Corrida de "Sair" (console com servidor simulado que segura a resposta): **antes** acesso=True e `situacao.bin` gravado depois de sair; **depois** acesso=False, sem arquivo.
- Só leitura na tela (headless, F1, conta vencida): **antes** arrastar a barra levava do movimento 6335 a 3168 e "Linha anterior" a 3167, sem aviso; **depois** fica em 6335, a barra volta, 1 aviso para 10 arrastes.
- `SessionVault` no Linux: `sessao.bin` com modo 600, `Clear` apaga os `.tmp`.

## Não deu para conferir
- DPAPI e o aviso de erro de verdade no Windows (.exe). `LastEmail` com arquivo bloqueado (no Linux como root lê sempre).
- Aviso sem janela dona (precisa de erro sem janela principal visível).

## Testes alterados
Nenhum. O teste antigo do `ErrorBurstFilter` (DeskErros01Tests) passa igual.

## Pendências
- No PC: com o teste encerrado, arrastar a barra e usar Anterior (deve aparecer 1 aviso e a simulação não mexer); "Sair da conta" logo ao abrir.
