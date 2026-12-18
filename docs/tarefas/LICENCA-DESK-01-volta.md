## LICENCA-DESK-01: relatório
Ficha: `docs/tarefas/LICENCA-DESK-01.md` (aprovada pelo Igor em 18/12, com as 6 recomendações: login ao abrir, só leitura ao vencer, 2 aparelhos no total, tudo pelo módulo `code` do servidor, conferir a cada 6 h, mesmos termos da web). Imagem: `docs/tarefas/licenca-desk-01/referencia-telas.png`. Fotos e roteiro sem tela: project files `licenca-desk-01/fotos/` e `licenca-desk-01/script/`.

**Feito:**
- S1 (Core): `AccessSnapshot` lê a resposta de `platform_access_v1` e grava o cache; `LicenseEvaluator` decide a situação (teste, licença, vencido, limite, bloqueado, sem internet até 7 dias, relógio voltado) e os textos do rodapé iguais aos da web; `SecretRedactor` tira token e senha do registro de erros.
- S2 (App): `AccountApi` (mesmas rotas e mesma chave publicável da web; nenhuma chave secreta), `SessionVault` (sessão e situação em `%LOCALAPPDATA%\CncStudio\conta`, cifradas com DPAPI por P/Invoke, sem pacote novo; senha nunca gravada), `DeviceIdentity` (hash do MachineGuid com sal), `AccountService` (confere ao abrir e a cada 6 h; 401 volta para Entrar).
- S3: janela Entrar / Criar conta / Confirme o e-mail. "Esqueci a senha" manda o link do site (a senha nova é criada no Code web). "Agora não" deixa abrir só para ver.
- S4: selo no rodapé (clique abre Conta), janela Conta com aparelhos, última confirmação, código de licença e Sair da conta.
- S5: só leitura em um ponto só (`LicenseGate`): simular (▶, fim, linha, passe), salvar programa, salvar trabalho do CAM, gerar, copiar e enviar ao Code; Assist, Otimizador e Macro com cadeado. Se o teste vence com o app aberto, ainda deixa salvar o trabalho daquela abertura. Avisos: teste encerrado, conecte para confirmar, limite de aparelhos, computador bloqueado.

**Arquivos:** `src/CncStudio.Core/Account/` (3 novos), `src/CncStudio.App/Account/` (8 novos), `MainWindow.Account.cs` (novo), `MainWindow.axaml(.cs)`, `MainWindow.Modules.cs`, `Diagnostics/ErrorHandling.cs` (1 linha), `Graphics/GraphicsPanel.axaml.cs`, `Modules/CamView`, `JobView`, `LatheJobView`, `LatheCamView` (travas), `tests/CncStudio.Core.Tests/LicenseEvaluatorTests.cs` (novo).

**Testes:**
- Aprovados: `LicenseEvaluatorTests` + `SecretRedactorTests` (21). Suíte do Core no portão do S1: 2789 aprovados, 2 pulados (já eram). S2 a S5 não mexem no Core.
- Reprovados: nenhum.
- Não executados: suíte completa de novo depois do S1 (Core não mudou); fica com a Prévia.
- Teste mestre (8 G-codes): verde (na suíte do S1).
- Testes alterados: nenhum.
- Conferência sem tela (servidor simulado, `licenca-desk-01/script`): 9 cenários ok, ver `fotos/cenarios.txt`. Servidor real: só "senha errada" → "E-mail ou senha incorretos." (rotas e chave conferidas, sem criar conta).

**Limitações e pendências:**
- Não deu para testar aqui: DPAPI e MachineGuid (só Windows; no Linux grava sem cifrar, com permissão só do dono), cadastro real com e-mail, código de licença real, `platform_release_device_v1` real, o .exe instalado.
- O servidor não lista os aparelhos da conta: a tela de limite mostra "N de 2", sem a lista da imagem.
- Senha mínima ficou 6 (como a web), não 8 como na imagem.
- Bloqueio pelo painel vale na próxima conferência (até 6 h com internet; até 7 dias offline).
- Licença no cliente pode ser burlada por quem altera o .exe; resposta assinada pelo servidor seria ficha própria com Supabase.
- Roteiros sem tela antigos (DESK-CONFERE-01) agora param na tela Entrar: usar `AccountService.Current` com servidor simulado, como no script desta ficha.

**Como validar (Igor no .exe):**
1. Apagar `%LOCALAPPDATA%\CncStudio\conta` e abrir o .exe: aparece "Entrar no Casillas".
2. Criar conta com um e-mail de teste, confirmar pelo link, tocar "Já confirmei, entrar": rodapé "teste: 30 dias"; a web mostra os mesmos dias.
3. Sair e entrar com a sua conta: rodapé "licença vitalícia"; F1 simula até o fim.
4. Desligar a internet e reabrir: continua liberado, rodapé "sem internet · confirmar em N dias".
5. No painel, vencer o teste da conta de teste e reabrir: aviso "Seu teste grátis terminou"; ▶ e Salvar mostram o aviso; Assist com cadeado.
