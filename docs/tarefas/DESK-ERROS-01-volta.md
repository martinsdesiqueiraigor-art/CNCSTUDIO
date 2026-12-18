<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoJW8vWbSYPLMB6mZE9AZYjT)_

## DESK-ERROS-01: relatório
**Feito:**
- S1-S2: erro não previsto no .exe agora grava o registro em `%LOCALAPPDATA%\CncStudio\registros\erros-AAAA-MM-DD.log` (versão, Windows, módulo, hora, pilha; nada do G-code), guarda o programa aberto em `registros\recuperar\` e mostra o aviso aprovado (Copiar detalhes, Abrir pasta do registro, Enviar por e-mail para casillas.usinagem.br@gmail.com, Continuar). Erro fora da tela: registra e avisa na próxima abertura. O mesmo erro em menos de 5 s mostra um aviso só. Registros: 30 dias, até 20 arquivos.
- S3: versão de uma fonte só, `CasillasVersion` = 1.3.0 no `Directory.Build.props`. O CI passa só build e commit: .exe da main `1.3.0+N.<commit>` (arquivo 1.3.0.N), Prévia `1.3.0-previa.N`, instalador lê a versão do próprio .exe, web mostra "1.3.0 (build N)". A versão aparece no rodapé à direita e no ⓘ, que virou "Sobre e licenças".
- Atalhos de teste só com `CASILLAS_TESTE_ERRO=1`: Ctrl+Shift+F12 (erro na tela) e Ctrl+Shift+F11 (erro que fecha).

**Arquivos:** `Directory.Build.props`, `src/CncStudio.Core/Diagnostics/` (AppVersion, ErrorReport, ErrorLogPolicy), `src/CncStudio.App/Diagnostics/` (ErrorHandling, ErrorDialog), `Program.cs`, `App.axaml.cs`, `MainWindow.Errors.cs` (novo), `MainWindow.axaml(.cs)`, `ThirdPartyLicensesWindow.axaml(.cs)`, `CncStudio.App.csproj`, `installer/CncStudio.iss`, `.github/workflows/ci.yml` e `previa.yml` (liberados pelo Igor em 18/12), `tests/CncStudio.Core.Tests/DeskErros01Tests.cs`, ficha e Volta.

**Testes:**
- Aprovados: suíte do Core 2.770 (10 novos em `DeskErros01Tests`), 2 pulados (achados 1 e 5 da T1, já conhecidos).
- Reprovados: nenhum.
- Não executados: nenhum da suíte. O CI (workflows e instalador) só roda no GitHub: confere na Prévia deste PR e no próximo merge na `main`.
- Teste mestre (8 G-codes): verde (na suíte).
- Testes alterados: nenhum.

**Conferido sem tela (Linux, 1280×720):** aviso de erro com cópia de segurança, segundo erro seguido sem novo aviso, aviso "Na última vez…", rodapé "Casillas Code 1.3.0 (build local)", janela Sobre. Fotos na pasta do projeto `desk-erros-01/fotos/`. Versão do build conferida no assembly com `-p:CasillasBuild=412` (1.3.0+412…, arquivo 1.3.0.412) e com o canal da Prévia.

**Limitações e pendências:**
- Não deu para conferir no Windows: os botões Abrir pasta e Enviar por e-mail (abrem o Explorer e o programa de e-mail), o .exe de arquivo único, o instalador (Inno lê a versão do .exe com `GetVersionNumbersString`) e se um erro dentro de um evento de teclado ou mouse do Windows chega ao tratador.
- A web passa de "1.0.N" para "1.3.0 (build N)": quem estiver com a página antiga recebe o aviso de versão nova uma vez.
- A Prévia continua sem rodar em PR rascunho (só Graphify); o .exe de teste sai quando o PR estiver pronto para revisão.

**Como validar (no .exe da Prévia deste PR):**
1. Abrir o .exe: o rodapé à direita mostra "Casillas Code 1.3.0 prévia (build N)"; o ⓘ abre "Sobre e licenças" com a mesma versão.
2. Fechar, criar a variável `CASILLAS_TESTE_ERRO=1` (no PowerShell: `$env:CASILLAS_TESTE_ERRO=1; .\CasillasCode.exe`), abrir `T1.nc` e apertar Ctrl+Shift+F12: aparece "Algo deu errado…", com a cópia de segurança. Testar Copiar detalhes, Abrir pasta e Enviar por e-mail. Continuar volta ao programa.
3. Ctrl+Shift+F11: o programa fecha. Abrir de novo: aparece "Na última vez o Casillas Code fechou por um erro".
4. F1 e T1 abrem, simulam e geram igual.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dvtyk2nK2iPvE5pqiF
