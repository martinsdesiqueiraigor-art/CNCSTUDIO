# Ficha DESK-ERROS-01: registro de erros, aviso amigável e versão visível no .exe
Tamanho: M (sobe para G só na S3, por tocar `.github/workflows/`) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 703f369 · Ramo: claude/project-thread-gq4w4a (sessão na nuvem)
Objetivo: num erro não previsto o .exe não fecha calado: grava um registro, mostra um aviso com "Copiar detalhes" e guarda o programa aberto; e a versão aparece na tela, vinda de um só lugar.
Ler: @desk-confere-01/DESK-CONFERE-01.md (seções "Versão hoje" e "Erro não tratado hoje"), @src/CncStudio.App/Program.cs, @.github/workflows/ci.yml
Pode mexer: `src/CncStudio.App/` (Program.cs, App.axaml.cs, Dialogs/ErrorDialog novo, MainWindow para mostrar a versão), `src/CncStudio.Core/Diagnostics/` (novo: texto do relatório e limpeza dos registros, sem NuGet), `Directory.Build.props`, `installer/CncStudio.iss`, testes novos no Core. S3: `.github/workflows/ci.yml` e `previa.yml` (**arquivo protegido: pedir liberação ao Igor**).
Não pode mexer: Web, CAM, simulação, formatos de arquivo, `PlatformModules.cs`, `account.js`.
Testes autorizados a mudar: nenhum.

## Fatias
**S1 · Registro e tratador global (App + Core)**
- `Program.Main` e `App`: tratar `AppDomain.UnhandledException`, `Dispatcher.UIThread.UnhandledException` e `TaskScheduler.UnobservedTaskException`.
- Grava em `%LOCALAPPDATA%\CncStudio\registros\erros-AAAA-MM-DD.log`: data e hora, versão, build, commit, Windows, módulo aberto (Code, CAM fresa, CAM torno…), tipo do erro e pilha. **Nada do conteúdo do programa ou do trabalho** (é do cliente). Guarda os últimos 30 dias ou 20 arquivos.
- Core: `ErrorReport` (monta o texto) e `ErrorLogRetention` (quais arquivos apagar), com teste.
- Gravar o registro nunca pode gerar outro erro (falha ao gravar = ignora).

**S2 · Aviso amigável (App)** (imagem de referência: `referencia-erro.png`, aguarda OK)
- Erro na tela (dispatcher): marca como tratado, guarda o texto do editor aberto em `registros\recuperar\<nome>-<hora>.nc` e mostra o aviso: título "Algo deu errado no Casillas Code", a linha da cópia de segurança, "Detalhes" recolhível, caminho do registro e os botões **Copiar detalhes**, **Abrir pasta do registro**, **Enviar por e-mail…** e **Continuar**.
- Erro fora da tela (o app vai fechar): grava o registro e, na próxima abertura, mostra "Na última vez o Casillas Code fechou por um erro" com os mesmos botões.
- Mesmo erro repetido em menos de 5 s mostra um aviso só.

**S3 · Versão de uma fonte só** (precisa da liberação de `.github/workflows/`)
- A versão base fica num lugar só (`Directory.Build.props`, ex.: 1.3.0). O CI passa só o número da execução e o commit, sem reescrever a versão: `InformationalVersion` = `1.3.0+412.703f369`; Prévia = `1.3.0-previa.<N>`. Instalador e web leem o mesmo número.
- A tela mostra: rodapé à direita "Casillas Code 1.3.0 (build 412)" e a mesma linha no topo da janela ⓘ, que passa a se chamar "Sobre e licenças". Build local mostra "build local".

## Pronto quando (o Igor no .exe)
1. O rodapé e o ⓘ mostram a mesma versão das Propriedades do .exe e do nome do instalador.
2. Com `CASILLAS_TESTE_ERRO=1` (atalho só para teste, sem efeito normal), Ctrl+Shift+F12 provoca um erro: aparece o aviso, "Copiar detalhes" põe o texto na área de transferência, a pasta abre com o `.log` do dia e o programa aberto está em `recuperar\`. Continuar volta ao app.
3. Erro fora da tela: o app fecha, e ao abrir de novo aparece o aviso da última vez.
4. F1 e T1 abrem, simulam e geram igual (golden 8 sem mudança).

## Decisões tomadas (Igor, 18/12/2026)
1. Imagem de referência do aviso (`desk-confere-01/referencia-erro.png` na pasta do projeto): aprovada.
2. Enviar por e-mail: casillas.usinagem.br@gmail.com (abre o e-mail do Windows com os detalhes, sem anexar programa).
3. Número da versão: o Igor não decidiu; a ficha segue com 1.3.0 (próximo depois do 1.2.0) e o build do CI.
4. `.github/workflows/` liberado para a S3.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
