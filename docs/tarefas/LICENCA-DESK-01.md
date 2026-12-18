# Ficha LICENCA-DESK-01: conta, teste de 30 dias e licença no .exe
Tamanho: G (licença e segurança) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 8b229aa · Ramo: ajuste-LICENCA-DESK-01 · Pasta: C:\Projetos\_worktrees\LICENCA-DESK-01
Objetivo: o .exe passa a exigir a mesma conta da web (login Supabase do projeto "Casillas"), com o mesmo teste de 30 dias, e libera Code, CAM, Assist, Otimizador e Macro conforme o servidor.
Ler: @src/CncStudio.Web/wwwroot/account.js · @src/CncStudio.Web/MainView.axaml.cs (seção "Conta e licença") · @src/CncStudio.App/App.axaml.cs
Pode mexer: `src/CncStudio.App/Account/` (novo), `src/CncStudio.App/Dialogs/` (janelas novas), `MainWindow*.cs` e `.axaml` (rodapé, menu Conta, travas), `src/CncStudio.App/CncStudio.App.csproj` (1 pacote, ver S2), testes novos em `tests/CncStudio.Core.Tests` só para a lógica pura (S1).
Não pode mexer: `supabase/`, servidor (`platform_access_v1` e demais RPC), `account.js`, `PlatformModules.cs`, `.github/workflows/`, painel de ativação, termos. Nenhuma mudança no Supabase nesta ficha.
Testes autorizados a mudar: nenhum.
Imagem de referência: `docs/tarefas/licenca-desk-01/referencia-telas.png` (aprovar antes do S3).

Pronto quando (o Igor no .exe):
1. Abre o .exe sem conta → tela Entrar; cria conta nova, confirma o e-mail, entra e vê "teste: 30 dias" no rodapé; a mesma conta na web mostra os mesmos dias.
2. Com a conta dele, o rodapé mostra "licença vitalícia" e tudo funciona.
3. Fecha e abre de novo: não pede senha. Desliga a internet: continua funcionando e mostra "sem internet · confirmar em N dias".
4. Com uma conta de teste vencida (o Igor muda a data no painel): o .exe abre e mostra arquivos, mas simular, salvar, gerar e exportar pedem licença; Assist, Otimizador e Macro ficam com cadeado.
5. "Sair da conta" libera a vaga; com 2 aparelhos em uso, um terceiro mostra "Conta já em uso em 2 aparelhos".

Decisões já tomadas (Igor, 18/12, e `docs/transicao/decisoes.md`):
- Teste grátis de 30 dias com conta criada pelo próprio usuário; mesma conta, mesmo login e mesmos 30 dias da web. Conta do Igor é vitalícia.
- A licença vale para Code, CAM, Assist, Otimizador e Macro.
- Servidor decide teste e licença; nenhum segredo no cliente; vale 7 dias sem internet; 2 aparelhos por conta.

## Como a web faz hoje (lido em 8b229aa)
- `account.js` fala direto com o Supabase "Casillas" (`maayjshlsxvxtrgjpcep`) usando a chave **publicável** (pode ficar no app).
- Login por e-mail e senha (`/auth/v1/token?grant_type=password`), cadastro (`/auth/v1/signup`), troca de senha pelo link do e-mail; guarda `access_token` + `refresh_token` no navegador e renova sozinho.
- Situação: `rpc/platform_access_v1(p_device_id)` devolve `modules{slug:{state VALID|TRIAL|EXPIRED|DEVICE_LIMIT, valid_until, updates_until}}`, `trial.ends_at`, `devices{limit,used}`. A web guarda a última resposta (`cc.license`) e, sem internet, vale por 7 dias, recalculando os vencimentos pelo relógio.
- Código de licença: `rpc/platform_activate_v1(p_license_code, p_device_id)`. Sair: `rpc/platform_release_device_v1(p_device_id)`.
- Code web: abre e edita sem conta; simular, salvar e exportar pedem conta (teste ou licença). Macro, Otimizador e CAM web travam com "🔒 Licença" e "Comprar licença" (WhatsApp).
- As funções `platform_*` vivem em outro repositório (não estão em `supabase/` daqui; as migrações daqui são do projeto antigo "Casillas Code"). Conferir a assinatura delas antes do S2, sem alterar nada.

## Como o .exe abre hoje
- `App.OnFrameworkInitializationCompleted` instala o tratamento de erros (DESK-ERROS-01) e abre a `MainWindow` direto. Sem login, sem licença, sem rede. Configurações em `%APPDATA%\CncStudio\config.json`, registros em `%LOCALAPPDATA%\CncStudio\registros`.

## Proposta

### Telas (ver imagem)
1. **Entrar** (ao abrir, sem sessão guardada): e-mail, senha, "Entrar", "Criar conta grátis", "Esqueci a senha" (abre `code.casillas.com.br`, onde a troca de senha já existe).
2. **Criar conta**: nome, e-mail, senha (mínimo 8), aceite de termos e privacidade (links para o site); depois "Enviamos um link…", "Reenviar e-mail", "Já confirmei, entrar". O link do e-mail confirma pelo site; o .exe só tenta entrar de novo.
3. **No uso**: rodapé com "teste: N dias" (amarelo), "licença vitalícia"/"licença até dd/mm" (verde); menu **Conta** com e-mail, situação, aparelhos em uso, última confirmação, "Já tenho um código", "Sair da conta (libera este PC)".
4. **Teste encerrado**: aviso uma vez por abertura e rodapé vermelho "teste encerrado · só leitura"; botões "Continuar só vendo", "Já tenho um código", "Comprar licença" (mesmo link da web).
5. **Sem internet**: até 7 dias desde a última confirmação, tudo funciona e o rodapé diz "sem internet · confirmar em N dias". Passou de 7 dias (ou o relógio voltou para trás): só leitura até conectar.
6. **Limite de aparelhos / aparelho bloqueado**: lista os aparelhos da conta, "Usar outra conta", "Tentar de novo"; bloqueado mostra o e-mail do suporte.

### Onde guardar no Windows
- `%LOCALAPPDATA%\CncStudio\conta\sessao.bin`: `refresh_token`, `access_token`, e-mail, **cifrados com DPAPI** (`ProtectedData`, escopo do usuário do Windows) e entropia fixa do app. Outro usuário ou outro PC não consegue ler.
- `%LOCALAPPDATA%\CncStudio\conta\situacao.bin`: última resposta do servidor + hora da confirmação + maior hora já vista (detecta relógio voltado), também em DPAPI.
- Identificador do aparelho: SHA-256 de `MachineGuid` (registro do Windows) + sal fixo do app, em texto curto. Reinstalar o .exe não gasta vaga nova; copiar a pasta para outro PC não leva a vaga junto (DPAPI não abre lá).
- **Nunca**: senha guardada (nem cifrada); chave `service_role` ou qualquer chave secreta no .exe; tokens no `config.json` ou no registro de erros (o log de DESK-ERROS-01 deve filtrar `token`, `Authorization`, `apikey`).

### Verificação
- Ao abrir: renova o token se faltar < 1 min e chama `platform_access_v1`. Sem rede, usa `situacao.bin` (até 7 dias), recalculando vencimentos pelo relógio, como a web.
- Durante o uso: de novo a cada 6 h com o app aberto, ao abrir Conta e ao tocar "Tentar de novo". Falha de rede não interrompe o trabalho.
- Token recusado (401) ou sessão revogada: volta para Entrar, sem perder o arquivo aberto.

### Ao vencer (teste acabou, licença vencida, offline > 7 dias)
- Recomendação: **só leitura**, igual à web: abre e mostra programas e trabalhos (Code e CAM), mas simular, salvar, salvar como, gerar G-code, exportar e DNC pedem licença. Assist, Otimizador e Macro com cadeado. Nunca apaga nem trava arquivo do usuário. Se havia trabalho sem salvar quando venceu durante o uso, deixa salvar aquela vez.

### Como o Igor libera ou bloqueia
- Pelo painel de ativação que já existe (`platform_admin_overview_v1`): estender teste, criar licença, bloquear aparelho, liberar vaga. O .exe só lê. Bloqueio vale na próxima verificação (até 6 h com internet; até 7 dias se o PC ficar offline, limite aceito).
- Nada novo no servidor nesta ficha. Se o painel não tiver algo que o Igor precisar (ex.: ver qual aparelho é Windows), vira ficha própria com ordem para o Supabase.

### Limites honestos
- Licença no cliente sempre pode ser burlada por quem altera o .exe; o objetivo é impedir uso casual sem conta. Resposta assinada pelo servidor (Ed25519, chave pública no .exe) é uma melhoria possível, mas mexe no Supabase: ficha própria, só com ordem.

## Fatias
- **S1 · Lógica pura (Core, com testes):** `AccountState` e `LicenseEvaluator`: lê o JSON de `platform_access_v1`, decide estado por módulo, recalcula vencimentos offline, regra dos 7 dias, relógio voltado, texto do rodapé ("teste: N dias", "último dia"…). Sem rede, sem NuGet. Testes xUnit da classe nova.
- **S2 · Cliente e cofre (App):** `SupabaseAuthClient` (HttpClient: entrar, cadastrar, renovar, sair, `platform_access_v1`, `platform_activate_v1`, `platform_release_device_v1`) e `SessionVault` (DPAPI, pacote `System.Security.Cryptography.ProtectedData` só no App). Id do aparelho por `MachineGuid`. Filtro de tokens no log.
- **S3 · Telas Entrar e Criar conta** (imagem aprovada), abertas antes da `MainWindow` quando não há sessão.
- **S4 · Rodapé, menu Conta, código de licença e Sair da conta.**
- **S5 · Travas:** só leitura (simular, salvar, gerar, exportar, DNC) e cadeado em Assist, Otimizador, Macro; avisos de teste encerrado, sem internet, limite e bloqueado; verificação a cada 6 h.
- **S6 · Conferência:** cenários com servidor simulado (resposta gravada) no Linux, fotos 1280×720 de cada tela; F1 e T1 abrem e simulam com conta em teste; Volta com o que só dá para testar no .exe (DPAPI, `MachineGuid`, cadastro real).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.

## Decisões do Igor (com recomendação)
1. **Pedir login ao abrir** o .exe (recomendado) ou só na hora de simular/salvar, como a web.
2. **Ao vencer: só leitura** (recomendado: abre e mostra, não simula/salva/gera) ou bloqueio total.
3. **Aparelhos: 2 no total por conta**, somando web e PC (recomendado, já decidido), ou 2 + 1 PC à parte. Com 2, quem usa celular e PC já enche a conta.
4. **Teste entra no CAM, Assist, Otimizador e Macro do .exe pelo estado do módulo `code`** do servidor (recomendado, porque não há módulo "assist"/"cam desktop" lá), ou criar módulos próprios no servidor (ficha Supabase à parte).
5. **Verificar a cada 6 h** com o app aberto (recomendado) ou só ao abrir.
6. **Aceite de termos na tela Criar conta**: precisa do endereço dos termos no site (já existem links na web; usar os mesmos).
