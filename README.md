<p align="center"><img src="branding/assinatura-claro.svg" width="460" alt="Casillas Code"></p>

# Casillas CNC

Plataforma de usinagem: editor e simulador de programas CNC, CAM, envio para a máquina, geradores de programa e aulas. Fanuc, Siemens e MCS série 500, fresa e torno.
**Roda no seu aparelho: o programa não é enviado a nenhum servidor.**

- **Web e celular:** https://code.casillas.com.br (instala como app pelo navegador)
- **Windows:** https://casillas.com.br/baixar/

> **Nada do CAM foi testado em máquina real.** A simulação é verificação, nunca garantia: simule e rode a primeira vez no ar.

## Produtos

| Produto | O que faz | Onde |
|---|---|---|
| [Code web](docs/produtos/code-web.md) | editor e simulador 2D/3D no navegador | web e celular |
| [Code desktop](docs/produtos/code-desktop.md) | o mesmo no PC, sem internet, com CAM e Assist | Windows |
| [DNC](docs/produtos/dnc.md) | envia e recebe programas pela RS-232 | web (Chrome, Edge) e Windows |
| [CAM](docs/produtos/cam.md) | do DXF, STEP ou STL ao programa | Windows (na web, só o CAM rápido) |
| [Assist](docs/produtos/assist.md) | plano e orçamento da peça | Windows |
| [Macro](docs/produtos/macro.md) | geradores de programa de fresa | web e Windows |
| [Otimizador](docs/produtos/otimizador.md) | acha repetições; saída só para simulador | web e Windows |
| [Academy](docs/produtos/academy.md) | aulas e testes, em rascunho | web |
| [Loja](docs/produtos/loja.md) | catálogo em teste | web |
| [Biblioteca](docs/produtos/biblioteca.md) | banco de códigos G | em breve |
| [Calculadoras](docs/produtos/calculadoras.md) | cálculos de usinagem | app separado, `Casillas_app_2` |

Os comandos que o simulador entende estão em [code-web.md](docs/produtos/code-web.md#o-que-o-simulador-entende-vale-para-a-web-e-para-o-desktop).

## Documentação

| Arquivo | Para quê |
|---|---|
| [docs/PLANO-MESTRE.md](docs/PLANO-MESTRE.md) | objetivo, onde estamos e próximos passos (ler primeiro) |
| [docs/ARQUITETURA.md](docs/ARQUITETURA.md) | como o programa é feito e para onde vai |
| [docs/produtos/](docs/produtos/README.md) | um arquivo por produto |
| [docs/transicao/decisoes.md](docs/transicao/decisoes.md) | decisões que valem |
| [docs/tarefas/](docs/tarefas/) | fichas e relatórios de cada entrega |
| [docs/testes/](docs/testes/) | roteiros das peças de teste F1 (fresa) e T1 (torno) |
| [CLAUDE.md](CLAUDE.md) e [AGENTS.md](AGENTS.md) | regras para agentes |
| [docs/historico/](docs/historico/) | planos e estados antigos |

## Instalar no Windows

1. Baixe o instalador em https://casillas.com.br/baixar/ (ou na última [Release](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/releases/latest)).
2. O programa não é assinado. Se o SmartScreen avisar, clique em **Mais informações → Executar assim mesmo**.
3. Entre com a conta Casillas, a mesma da web. Conta nova tem 30 dias de teste.

## Compilar e rodar a partir do código (Windows 11)

1. Instale o **.NET 10 SDK**: https://dotnet.microsoft.com/download/dotnet/10.0
2. Na pasta do projeto:

```powershell
dotnet test                                # roda os testes do Core
dotnet run --project src/CncStudio.App     # abre o programa
```

Para testar desempenho com um arquivo grande (10 MB):

```powershell
.\tools\gerar-arquivo-grande.ps1           # cria GRANDE.nc na pasta atual
```

### Versão web

`src/CncStudio.Web` fica fora da solução porque precisa do workload de WebAssembly:

```bash
dotnet workload install wasm-tools
dotnet publish src/CncStudio.Web -c Release -o publish/web   # site estático em publish/web/wwwroot
```

Os `.wasm` saem comprimidos em brotli: o servidor precisa mandar `Content-Encoding: br` para eles (o Cloudflare Pages faz isso pelo `wwwroot/_headers`).

## Prévias e publicação

- **Prévia:** cada envio nos ramos `dev`, `ajuste-*`, `fase-*` e `ext-*` roda os testes, publica a web em `https://<ramo>.casillas-code.pages.dev` e gera um `.exe` de teste em **Actions → Prévia → Artifacts**. Ramos com outro nome (ex.: `claude/*`) não geram prévia; ela sai no merge para o `dev`.
- **Oficial:** só o que entra na `main` publica a web, o painel de ativação e a Release com o instalador.

## Estrutura

```
CncStudio.sln
src/CncStudio.Core/          Lógica e geometria, sem tela e sem pacotes NuGet
  Dialects/ Lexing/ Parsing/ Fanuc, Siemens e MCS; avisos em português
  Execution/ Trajectory/     Execução passo a passo, movimentos e tempo
  Simulation/ Scene/         Remoção de material e o que o 3D desenha, igual na web e no PC
  Setup/ Statistics/ Reports/ Editing/  Setup, estatísticas, folha de setup, funções do editor e ciclos
  Dnc/                       Perfis de porta e preparo do programa
  Cam/ Cam3D/                CAM de fresa e torno, pós, banco de ferramentas, 3D
  Assist/ Generators/ Optimizer/ Academy/  Um por produto
  Account/ Diagnostics/ Preferences/       Licença, erros e configurações
src/CncStudio.App/           Desktop (Avalonia)
src/CncStudio.Web/           Web e celular (WebAssembly; 3D em wwwroot/scene3d.js)
src/CncStudio.Step/          Leitura de STEP (OpenCASCADE), só no desktop
tests/                       Testes do Core e do STEP, e peças de teste
samples/                     Programas de exemplo
content/academy/             Aulas do Academy
admin/ supabase/             Painel de ativação e modelos do banco de licenças
installer/ tools/            Instalador, fotos da interface e utilitários
docs/                        Documentação
```

O nome interno do código continua `CncStudio`.

## Licença

© 2026 Casillas CNC. Todos os direitos reservados.
O código está visível, mas não é livre: usar, copiar, modificar ou distribuir pede autorização por escrito. O uso do programa segue os [termos de uso](https://code.casillas.com.br/termos.html).
Componentes de terceiros mantêm as licenças deles: [THIRD-PARTY-NOTICES.md](src/CncStudio.App/THIRD-PARTY-NOTICES.md).
