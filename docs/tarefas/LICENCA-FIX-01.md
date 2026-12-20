# Ficha LICENCA-FIX-01: corrigir os achados da revisão na licença e no aviso de erro do .exe
Tamanho: G (licença é sempre G) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em f20dca9 · Ramo: `ajuste-LICENCA-FIX-01` · Pasta: C:\Projetos\_worktrees\LICENCA-FIX-01
Objetivo: fechar os achados do robô de revisão (Graphify) no PR 310 que são reais, sem mudar o comportamento combinado da LICENCA-DESK-01 e da DESK-ERROS-01.
Ler: `src/CncStudio.App/Account/AccountService.cs`, `src/CncStudio.App/Graphics/GraphicsPanel.axaml.cs`, `src/CncStudio.App/Account/SessionVault.cs`
Pode mexer: `src/CncStudio.App/Account/*`, `src/CncStudio.App/Graphics/GraphicsPanel.axaml.cs` (só os pontos de simulação), `src/CncStudio.App/Diagnostics/ErrorHandling.cs`, `src/CncStudio.Core/Diagnostics/ErrorLogPolicy.cs`, testes novos em `tests/CncStudio.Core.Tests/`
Não pode mexer: Supabase, RPCs, `account.js` (web), termos, regras da licença (2 aparelhos, 30 dias, 7 dias offline, só leitura), CAM, G-code
Testes autorizados a mudar: nenhum. (O teste atual do `ErrorBurstFilter` continua passando com a correção da S3; conferido à mão.)
Decisões já tomadas: as da LICENCA-DESK-01 (só leitura = abre e mostra, não simula, salva, gera nem exporta).

## Achados conferidos no código (dev f20dca9)
| # | Achado do robô | Conferido | Gravidade |
|---|---|---|---|
| A1 | Só leitura ainda simula: a barra, "linha anterior", "passe anterior", "ir para a linha" e o fim do G00 chamam `GoToMove` → `RunToMove` sem `LicenseGate` (só Play, Fim, Próxima linha e Próximo passe checam) | **Real.** A barra também vai **para frente**, então dá para simular o programa inteiro arrastando. `GraphicsPanel` linhas 119, 136, 375, 384, 405, 666 e 826 | **Alta** |
| A2 | Checagem da conta em andamento + "Sair" → ao voltar, a checagem grava a situação e libera de novo | **Real.** `CheckAsync` não confere se a sessão ainda é a mesma depois do `await`; ainda regrava `situacao.bin` depois do `Clear` | **Alta** |
| A3 | Qualquer 400/401/403 apaga a sessão | Real, mas é a regra combinada ("sessão revogada ou vencida: volta para Entrar"). O RPC usa 401/403 para isso. Manter; só registrar o motivo no log | Baixa, sem mudança |
| A4 | `Sair`: o logout offline escapa de `AccountApi.SignOutAsync` | Real no método, mas `AccountService.SignOutAsync` já pega `AccountOfflineException` e apaga a sessão. Sem efeito para o usuário; ajuste de 1 linha para ficar claro | Baixa |
| A5 | `SessionVault.Write`: fora do Windows, o `.tmp` nasce com permissão padrão antes do `chmod` | Real só no Linux/Mac (o .exe é Windows, com DPAPI). Corrigir criando o arquivo já com modo 600 | Baixa |
| A6 | `Clear` não apaga `sessao.bin.tmp`/`situacao.bin.tmp` que sobrem de uma gravação que falhou | Real. No Windows o resto está cifrado para o mesmo usuário | Baixa |
| A7 | `LastEmail` (leitura) não pega `UnauthorizedAccessException` | Real; abriria a tela Entrar com erro se o arquivo estiver bloqueado | Baixa |
| A8 | `ErrorBurstFilter`: erro que repete a cada < 5 s nunca mais aparece | Real: o tempo é renovado mesmo quando o aviso é suprimido | Média |
| A9 | Aviso de erro sem janela dona: a trava `_showing` solta na hora, abrem vários avisos | Real (`dialog.Show()` não espera). Só acontece sem janela principal visível | Baixa |
| A10 | Erro fatal fora da linha da tela não guarda cópia do programa aberto | Real: a cópia só é lida na linha da tela. Solução: guardar a última cópia conhecida (texto e nome) a cada edição/salvar e usar essa | Média |

## Fatias
**S1 (A1): a simulação respeita o só leitura em todos os caminhos.**
- Um ponto só: `GoToMove` e o `RunToMove` da linha 826 passam por uma checagem silenciosa (`LicenseGate.FullAccess`). Sem acesso: não simula, a barra volta para onde estava e o aviso aparece **uma vez** por arraste (não um por movimento).
- Conferir todo `Enqueue` que simula (abrir arquivo, trocar ferramenta, setup) e listar na Volta o que foi checado.
- Prova: roteiro headless do `licenca-desk-01/script` com a conta falsa vencida: arrastar a barra, Anterior, ir para a linha → material não muda, 1 aviso.

**S2 (A2, A4): sair da conta é definitivo.**
- `AccountService` ganha um número de geração da sessão. `CheckAsync` guarda o número antes do primeiro `await` e, se mudou (saiu, entrou com outra conta), descarta o resultado: não grava `situacao.bin` nem muda o estado.
- `AccountApi.SignOutAsync`: o `catch` do logout pega também `AccountOfflineException` (a vaga já foi liberada).
- Prova: teste com `HttpMessageHandler` falso que segura a resposta de `platform_access_v1`, chama `SignOutAsync` no meio, solta a resposta → estado continua "sem conta" e não existe `situacao.bin`. Se o `AccountService` não puder ser testado no Core, a lógica da geração vai para uma classe pequena no Core (`SessionGeneration`) com teste xUnit, e o resto pelo roteiro headless.

**S3 (A8): aviso de erro repetido.** `ErrorBurstFilter` só renova o tempo quando mostra. Teste novo: "A" a cada 2 s por 12 s aparece em 0, 6 e 12 s. O teste atual continua igual e passando.

**S4 (A5, A6, A7, A9, A10): ajustes pequenos.**
- `SessionVault.Write`: fora do Windows cria o `.tmp` com `UnixCreateMode` 600 (sem janela aberta); `Clear` apaga também os `.tmp`; `LastEmail` pega `UnauthorizedAccessException`.
- `ErrorHandling`: sem janela dona, `_showing` só solta quando o aviso fecha (`Closed`).
- `ErrorHandling.Record`: fora da linha da tela usa a última cópia conhecida do programa (guardada pela janela principal ao editar/salvar), nunca lê a tela de outra linha.

**S5 (conferência).** Suíte do Core uma vez + teste mestre (8 G-codes). Roteiro headless da licença (cenários do `licenca-desk-01/fotos/cenarios.txt` + arrastar a barra vencido + sair durante a checagem). F1 e T1 não mudam (não é área de G-code).

## Pronto quando (o Igor no .exe)
1. Com o teste encerrado, arrastar a barra ou usar Anterior não mexe na simulação e mostra o aviso uma vez.
2. "Sair da conta" logo depois de abrir o programa: continua fora, mesmo esperando 1 minuto.
3. O resto igual: entrar, teste de 30 dias, ativar código, aviso de erro e botões dele.

## O que NÃO fazer
- Não mudar regra da licença, dias, aparelhos, nem o servidor. Não mexer no Supabase.
- Não trocar "só leitura" por "fecha o programa" nem bloquear abrir/ver arquivo.
- Não pôr token, e-mail ou senha em log, teste ou foto.

## Pendente para o Igor decidir
- Nenhuma decisão de produto. Só o OK da ficha (G).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/LICENCA-FIX-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
