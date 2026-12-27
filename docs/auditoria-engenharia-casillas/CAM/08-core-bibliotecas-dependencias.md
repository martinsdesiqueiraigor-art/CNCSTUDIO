# CAM 08: Core, bibliotecas e dependências

Commit auditado: 0d5765b

Regra deste documento: **estar no projeto não prova uso**. A coluna "O que é usado" cita a chamada. A licença só aparece como verificada quando foi lida no próprio pacote (arquivo `.nuspec` ou texto de licença no cache local) ou no repositório. Não houve consulta à internet.

## 1. Resumo

- O `CncStudio.Core` **não usa nenhuma biblioteca de terceiros** (`src/CncStudio.Core/CncStudio.Core.csproj:3-12`). Geometria 2D, DXF, STL, percurso, pós, interpretador, simulação e desenho por software são código próprio.
- A única biblioteca de CAD é o **OpenCASCADE 7.9.3**, só no desktop, e só para **ler STEP e transformar em triângulos**. Não há sólido exato (B-rep) disponível para o CAM.
- Não há biblioteca de CAM, de offset de contorno (como Clipper) nem de colisão.
- Gráfico: OpenGL próprio no desktop, three.js r169 na web, desenho por software no Core.
- Riscos de licença: itens "a confirmar" no aviso de terceiros do desktop; versão web sem aviso para as bibliotecas compiladas nela; LGPL do OpenCASCADE dentro de um `.exe` único.

## 2. Configuração de compilação

| Item | Valor | Evidência |
|---|---|---|
| Plataforma | `net10.0`, `Nullable` ligado, `LangVersion latest` | `Directory.Build.props:4-10` |
| Versão do produto | 1.3.0 | `Directory.Build.props` |
| SDK | 10.0.100, `rollForward latestFeature` (aqui: 10.0.116) | `global.json` |
| Aviso = erro | só no Core | `CncStudio.Core.csproj`; o App compila com 2 avisos CS0108 (`Start/ExamplesDialog.cs:145`, `Modules/LatheProfileView.Inspect.cs:192`) |
| Código não gerenciado | `AllowUnsafeBlocks` no App | `CncStudio.App.csproj:11` |

Projetos e referências: [01, item 2](01-arquitetura-geral.md).

## 3. Bibliotecas por assunto

| Assunto | O que é usado de verdade | De terceiros? |
|---|---|---|
| CAD (STEP) | `StepMeshReader` → `OcctShape.ImportStep` e `Triangulate` | **OpenCASCADE** via OcctNet.Wrapper |
| CAD (malha) | `StlReader`, `MeshFeatures`, `HoleRecognizer` | não |
| Geometria 2D | `src/CncStudio.Core/Cam` e `Geometry` | não |
| CAM (percurso) | `CamOperations`, `Adaptive`, `Cam3D/*` | não |
| Simulação | `HeightMap`, `VoxelStock`, `TurningStock` | não |
| Gráfico no desktop | `GlSceneView` (OpenGL com shaders próprios), `SceneRenderer` | Avalonia dá o contexto OpenGL |
| Gráfico na web | `wwwroot/scene3d.js` | **three.js** |
| Interface | Avalonia 11.3.22, AvaloniaEdit 11.3.0 | sim |
| Importar | DXF e STL próprios; STEP pelo OpenCASCADE (só desktop) | misto |
| Exportar | G-code, JSON, STL e folha HTML próprios; PDF na web | **jsPDF** e **html2canvas** só no PDF da web |
| Serial (DNC) | `SerialPort` no desktop; `navigator.serial` na web | System.IO.Ports |

## 4. NuGet direto

| Biblioteca | Versão | Licença | Projeto | Finalidade | O que é usado | Limitações |
|---|---|---|---|---|---|---|
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | 11.3.22 | MIT (verificada no `.nuspec`) | App | Janela e controles | `Program.cs:9-28`, todas as telas | O teste de tela precisa de Windows |
| Avalonia.Fonts.Inter | 11.3.22 | Pacote MIT; fonte Inter é OFL | App | Fonte | `Program.cs` | nenhuma relevante |
| Avalonia.AvaloniaEdit | 11.3.0 | MIT (verificada) | App e Web | Editor de G-code | `Highlighting/*`, `ProblemMarks.cs`, `LineMotionRenderer.cs` | |
| System.IO.Ports | 10.0.16 | MIT (verificada) | App | Porta serial | `Dnc/SerialDncPort.cs:38`, `47-49` | Sem teste automático |
| OcctNet.Wrapper | 0.1.1 | MIT **declarada**, sem o texto no pacote | Step | Ler STEP | `StepMeshReader.cs:47-61` | Ver item 6 |
| Avalonia.Browser, Avalonia.Themes.Fluent | 11.3.22 | mesma família, MIT | Web | Interface no navegador | `src/CncStudio.Web/Program.cs:13-28` | Transitivas não conferidas: o projeto web não foi restaurado aqui |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT (verificada) | Testes | Rodar testes | | Não vai no produto |
| xunit | 2.9.3 | Apache-2.0 (verificada) | Testes | Testes | 2.180 `[Fact]` e 255 `[Theory]` no Core.Tests | Não vai no produto |
| xunit.runner.visualstudio | 3.1.1 | Apache-2.0 (verificada) | Testes | Adaptador | | Não vai no produto |
| Avalonia.Headless, Avalonia.Skia | 11.3.22 | MIT | `tools/CncStudio.Screenshots` | Fotos da tela | | Não vai no produto |

## 5. NuGet transitivo que chega ao desktop

Uso direto no nosso código: **nenhum**. Entram porque o Avalonia ou o OcctNet precisam deles. Por exemplo, não há `using SkiaSharp` em `src/`.

| Biblioteca | Versão | Licença |
|---|---|---|
| Avalonia.FreeDesktop, .Native, .Remote.Protocol, .Skia, .Win32, .X11 | 11.3.22 | MIT |
| Avalonia.BuildServices | 11.3.2 | MIT. Só na compilação. **Tenta enviar telemetria** ao site do Avalonia: a compilação desta auditoria tentou e o acesso foi bloqueado |
| Avalonia.Angle.Windows.Natives | 2.1.25547.20250602 | BSD de 3 cláusulas (arquivo de licença do pacote) |
| SkiaSharp e NativeAssets | 2.88.9 | MIT |
| HarfBuzzSharp e NativeAssets | 8.3.1.1 | MIT |
| MicroCom.Runtime | 0.11.0 | MIT |
| Tmds.DBus.Protocol | 0.21.3 | MIT |
| runtime.*.runtime.native.System.IO.Ports | 10.0.16 | MIT |

Transitivos só de teste: Microsoft.CodeCoverage e TestPlatform 17.14.1 (MIT), Newtonsoft.Json 13.0.3 (MIT), xunit.* (Apache-2.0), xunit.abstractions 2.0.3 (**não verificada**: o pacote só traz um endereço).

## 6. OpenCASCADE (única biblioteca de CAD)

### O que entra e o que sai

```mermaid
flowchart LR
  A["Arquivo STEP"] --> B["Arquivo temporário"]
  B --> C["OcctShape.ImportStep"]
  C --> D["Triangulate: 0,05 mm e 0,2 rad"]
  D --> E["TriangleMesh (triângulos em mm)"]
  E --> F["MeshFeatures, HoleRecognizer: planos e cilindros refeitos por cálculo"]
  F --> G["CAM e Assist"]
```

| Recurso do pacote | Usado? | Evidência |
|---|---|---|
| Importar STEP | **sim** | `StepMeshReader.cs:47` |
| Teste de forma vazia (`IsNull`) | **sim** | `StepMeshReader.cs:48` |
| Triangulação | **sim** | `StepMeshReader.cs:53` |
| IGES | não | nenhuma chamada |
| Exportar STEP, STL ou IGES | não | nenhuma chamada |
| Booleanas, extrusão, revolução, caixas | não | nenhuma chamada |
| Faces e arestas exatas | não | nenhuma chamada |

**Consequências para o CAM:**

- Cilindro, plano, furo e parede são **reconhecidos de novo a partir dos triângulos**, com tolerância. A medida exata que está no STEP se perde.
- Cores, nomes, montagem, tolerâncias (PMI) e cotas do STEP não chegam ao programa.
- Superfícies soltas são retiradas do arquivo por busca de texto quando há sólido (`StepMeshReader.cs:101-167`).
- Percurso 3D roda sobre malha, não sobre a superfície.

### Bibliotecas nativas

O pacote traz 69 DLLs para Windows. O projeto retira 33 da publicação (`CncStudio.App.csproj:80-93`). Conferi as importações dos arquivos `.dll` (script próprio, sem executar no Windows):

| Conferência | Resultado |
|---|---|
| DLLs necessárias a partir de `OcctNetNative.dll` | 36 |
| DLLs retiradas que fariam falta | 0 |
| DLLs mantidas sem necessidade | 0 |

A lista está certa pela importação estática. Carga dinâmica não foi provada.

| Biblioteca nativa | Licença | Situação |
|---|---|---|
| OpenCASCADE 7.9.3 | LGPL 2.1 com exceção | registrada no aviso |
| FreeType, zlib, libpng, bzip2 | livres permissivas | texto "a confirmar" no aviso |
| brotli | "MIT (provável; a confirmar)" | versão e licença "a confirmar" |
| Visual C++ Runtime | termos da Microsoft | "a confirmar" |

## 7. JavaScript e fontes da web

Pasta `src/CncStudio.Web/wwwroot/lib`.

| Biblioteca | Versão | Licença | O que é usado | Limitações |
|---|---|---|---|---|
| three.js | r169 | MIT, texto em `LICENSE-three.txt` | `scene3d.js:4`, `18-45`, `203-245`: renderizador, malhas, linhas, luz | Só desenha. Não calcula colisão nem material |
| html2canvas | 1.4.1 | MIT | `setupsheet.js:19-60` | Só para o PDF da folha |
| jsPDF | 2.5.2 | MIT | `setupsheet.js:19-60` | Só para o PDF da folha. Avisos de segurança não consultados |
| Fonte Inter | 3.019 | OFL (registrada dentro do `.ttf`) | tela | O `.txt` da licença é excluído da publicação (`CncStudio.Web.csproj:47`) |
| DejaVu Sans Mono | 2.37 | Bitstream Vera (dentro do `.ttf`) | editor | idem |

O restante do JavaScript (5.878 linhas) é próprio.

## 8. Firmware da caixa DNC

`firmware/dnc-caixa` usa ESP-IDF 5.5.7, LVGL 9.5.0, o pacote da placa Waveshare 1.0.1 e `usb_host_msc` 1.3.1 (arquivo `dependencies.lock`). Não compartilha código com o .NET. Licenças: **não verificadas**.

## 9. Ferramentas do CI

| Item | Versão | Risco |
|---|---|---|
| Ações do GitHub | presas por SHA | bom |
| `wrangler` | `@3`, flutuante (`ci.yml:239-246`, `previa.yml:55`) | a versão muda sem aviso, com a chave do Cloudflare no ambiente |
| Inno Setup | sem versão (`ci.yml:114`) | instalador não reproduzível |

## 10. Riscos de licença

Isto é leitura técnica, não parecer jurídico.

| Risco | Gravidade | Evidência |
|---|---|---|
| Web sem aviso de terceiros para Avalonia, AvaloniaEdit, SkiaSharp, HarfBuzz e .NET. A licença MIT pede o texto junto da cópia | Média | busca por aviso ou licença em `src/CncStudio.Web`: só os arquivos de `lib/` |
| Aviso do desktop com campos "a confirmar" (OcctNet, zlib, libpng, bzip2, brotli, FreeType, Visual C++) | Média | `src/CncStudio.App/THIRD-PARTY-NOTICES.md:20-24`, `2361-2412` |
| O teste do aviso aceita "a confirmar" como preenchido | Baixa | `ThirdPartyNoticesTests.cs:36-45`, `96-97` |
| OpenCASCADE (LGPL) dentro do `.exe` único: trocar a biblioteca, que a licença permite ao usuário, fica mais difícil. O aviso registra uma condição do advogado; não foi verificada | Média | `ci.yml:82-88`, `THIRD-PARTY-NOTICES.md:5-10` |
| OcctNet.Wrapper 0.1.1: autor genérico, sem endereço do projeto e com os binários nativos prontos. Não dá para provar que são o OpenCASCADE 7.9.3 sem alteração | Média | `.nuspec` do pacote; `THIRD-PARTY-NOTICES.md:1832`, `2361-2363` |

## 11. Situação

| Item | Classificação | Base |
|---|---|---|
| Leitura STEP para malha | Validada no Linux | `StepMeshReaderTests`, 9 de 9 |
| Leitura STEP no Windows com as 33 DLLs a menos | Parcial | importação estática conferida; não executado |
| STEP na web | Ausente | sem referência a `CncStudio.Step` |
| Uso de faces exatas do STEP | Ausente | item 6 |
| Serial | Não validada | sem teste do lado do PC |
| PDF da folha na web | Não validada | sem teste |

## 12. Ideias para o TO-BE

1. Trazer do STEP as faces analíticas (plano, cilindro, cone) para não refazer medida por triângulo. Antes, avaliar se o wrapper atual entrega o tipo e os dados de cada face; isso não foi testado aqui.
2. Criar o aviso de terceiros da web e fazer o teste recusar "a confirmar".
3. Fixar a versão do `wrangler` e do Inno Setup.
4. Registrar a origem e o hash dos binários do OpenCASCADE.

## Questões pendentes

- Avisos de segurança de jsPDF 2.5.2, html2canvas, three.js e dos pacotes NuGet: exigem internet.
- Licenças do firmware e de `xunit.abstractions`.
- Dependências transitivas do projeto web.
- Se a publicação em `.exe` único atende à LGPL: é decisão jurídica.
