# 03 · Motor geométrico

Commit auditado: 0d5765b

Relacionados: [catálogo](02-catalogo-estrategias.md) · [fundamentos matemáticos](04-fundamentos-matematicos.md). Mapa de alturas e voxels: [estoque evolutivo](05-estoque-evolutivo.md).

## Resumo

| Item | Estado | Onde |
|---|---|---|
| STEP | Validada (9 testes), só como malha | `src/CncStudio.Step/StepMeshReader.cs` |
| B-Rep dentro do Core | **Ausente** | OpenCASCADE é usado só na leitura |
| STL binário e texto | Validada | `src/CncStudio.Core/Cam3D/StlReader.cs` |
| DXF em texto | Parcial | `src/CncStudio.Core/Cam/DxfImporter.cs` |
| Triangulação de superfícies | Feita pelo OpenCASCADE | `StepMeshReader.cs:53` |
| Booleanas de sólidos | **Ausente** no produto | só o teste do STEP usa `Cut` para criar a peça de teste |
| Deslocamento 2D | Parcial (defeito A1) | `src/CncStudio.Core/Cam/Contour.cs:123-230` |
| Deslocamento 3D de superfície | Ausente; a sobra engrossa a ferramenta | `src/CncStudio.Core/Cam3D/SurfaceRoughing.cs` |

```mermaid
flowchart LR
  A["STEP"] --> B["OpenCASCADE: lê e triangula"]
  B --> C["Orienta os triângulos"]
  S["STL"] --> M["TriangleMesh"]
  C --> M
  M --> F["MeshFeatures: faces e arestas pela malha"]
  F --> K["Contour: retas e arcos 2D"]
  D["DXF"] --> K
  M --> T["Drop-cutter: percurso 3D"]
  K --> P["Percurso 2.5D"]
  M --> L["Torno: corte por meridiano"]
  L --> Q["LatheProfile"]
  D --> Q
```

## Importação STEP

Classe `StepMeshReader`, método `Read` (`src/CncStudio.Step/StepMeshReader.cs:30`).

1. **Escolhe o que ler.** Se há sólido, tira do arquivo os modelos de superfície auxiliares, por edição do texto com expressões regulares (`PrepareGeometry`, `:122-167`).
2. **Lê** com `OcctShape.ImportStep` (`:47`). O OpenCASCADE converte a unidade para mm.
3. **Triangula** com desvio linear de **0,05 mm** e angular de **0,2 rad** (cerca de 11,5°) (`:30,53`). Os quatro pontos que chamam `Read` na tela usam esses valores padrão; o usuário não muda.
4. **Limpa** triângulos colapsados (`:70`) e **orienta** a malha (`:76`).

Testes que passaram (`StepMeshReaderTests`): volume da placa furada dentro de −0,5% a +0,1%; polegada vira mm; sólido com superfície auxiliar; dois corpos; arquivo inválido vira erro em português.

### O que se perde na conversão

| Perde | Consequência |
|---|---|
| Superfícies e curvas exatas | Todo cálculo 3D é sobre facetas com até 0,05 mm de erro |
| Faces e arestas do CAD | São **adivinhadas** pela dobra entre triângulos (padrão 30°, `src/CncStudio.Core/Cam3D/MeshFeatures.cs:117`) |
| Diâmetros exatos | São medidos das facetas |
| Montagem, corpos, nomes, cores, cotas e tolerâncias | Vários corpos viram uma malha só (comentário em `:22` e teste `Dois_corpos_viram_uma_malha`) |
| Roscas indicadas no CAD | O furo aparece liso |

O erro de 0,05 mm da malha é **maior** que a tolerância típica digitada no acabamento 3D (o código usa 0,02 mm como padrão em `SurfaceParams`, `src/CncStudio.Core/Cam3D/SurfaceFinish.cs:7`). Pedir 0,01 mm não deixa a peça mais exata que a malha. Não foi achado aviso sobre isso.

## Malhas

`TriangleMesh` (`src/CncStudio.Core/Cam3D/TriangleMesh.cs`): lista de triângulos em precisão dupla, sem lista de vizinhos guardada.

- **Fechada?** Cada aresta em exatamente dois triângulos, com vértices iguais até 1e-6 mm (`:79-84`).
- **Normais**: calculadas do triângulo; a normal gravada no STL é ignorada (`src/CncStudio.Core/Cam3D/StlReader.cs:69`). `MeshOrientation.MakeConsistent` (`src/CncStudio.Core/Cam3D/MeshOrientation.cs:35`) põe todas para fora. No STL a leitura não chama essa correção (`StlReader.Finish`, `:133-136`).
- **Giros**: só múltiplos de 90°, por troca de coordenadas e sem seno (`TriangleMesh.Turn`, `:153`). Não gera erro numérico. Peça inclinada precisa vir pronta do CAD.
- **Escala**: o STL não tem unidade. No trabalho é lido em mm, com aviso (`src/CncStudio.Core/Cam/JobPart.cs:93`).

### STL
Aceita binário (decidido pelo tamanho exato do arquivo, `:37-38`) e texto. Limite de 5 milhões de triângulos. Descarta e conta degenerados e números inválidos. Testes: `StlTests.Le_cubo_binario_e_texto`, `Descarta_triangulo_degenerado`.

### Faces, arestas e furos pela malha
- `MeshFeatures.Analyze`: junta triângulos vizinhos sem dobra forte e classifica plano, furo, pino, curva. Teste `MeshFeaturesTests.Caixa_tem_6_faces_planas_e_12_arestas_retas`.
- `WallSection.Of` (`src/CncStudio.Core/Cam3D/WallSection.cs:22`): corta a malha na altura da parede e fecha o laço. Furo e pino inteiros viram círculo; o resto vira **polígono**.
- `StepCorners` (`src/CncStudio.Core/Cam/StepCorners.cs:14-20`): refaz arcos a partir das facetas (folga de raio 0,01; ajuste 0,02; desvio máximo 0,06 mm).
- `HoleRecognizer`: ver F14 no catálogo.
- A operação guarda uma "impressão digital" da face (tipo, centro, direção, tamanho; tolerâncias 0,05 e 0,02 em `src/CncStudio.Core/Cam/JobGeometry.cs:39-41`). Se a peça mudar e a face não for achada, a operação para até reescolher.

## DXF

`DxfImporter` (`src/CncStudio.Core/Cam/DxfImporter.cs`).

| Entidade | Situação |
|---|---|
| LINE, ARC, CIRCLE, LWPOLYLINE, POLYLINE com curvatura | Lê |
| SPLINE, ELLIPSE, INSERT (bloco), texto, HATCH | Ignora, com contagem no aviso (`:148-156`) |
| DXF binário | Não lê |
| Unidade (`$INSUNITS`) | Polegada, pé, mm, cm, m. Outra ou ausente: trata como mm, com aviso |
| Plano da entidade (códigos 210/220/230) | **Não lê** (achado A8) |

Juntar pontas usa 0,001 mm (`:49`); fechar exige 1e-4 mm (`Contour.IsClosed`). Um DXF gravado com 3 casas e girado em ângulo qualquer pode não fechar: na sonda, 3 casas com 17° e 30° deu "cadeia aberta". Com 4 e 6 casas fechou, mas apareceram os erros do próximo item.

## Deslocamento 2D

`Contour.OffsetLeft` (`src/CncStudio.Core/Cam/Contour.cs:123-230`) desloca cada reta e arco de forma exata. Canto interno: encontro dos dois. Canto externo: arco em volta da quina. Recusa quando um trecho some, inverte ou o contorno se cruza.

**Defeito (A1).** Quando dois trechos são quase tangentes, por arredondamento do arquivo, o código cria um arco de concordância minúsculo (só exige mais que 1e-7 mm, `:166`). O pós arredonda para 0,001 mm, início e fim ficam iguais e o comando lê **círculo completo**.

**Efeito irmão (A7).** No canto quase tangente do outro lado, a mesma falta de tolerância dá o erro "O deslocamento não cabe neste contorno" (`:177`) em desenho perfeitamente usinável. Na sonda, o retângulo de cantos redondos girado 17° com 4 e 6 casas não gerou por fora nem por dentro.

A tangência é testada com 1e-9 no seno do ângulo (`:155`), bem mais apertado que os 1e-3 mm aceitos ao juntar o DXF. As duas tolerâncias não combinam.

## Interseções
- 2D: reta com reta, reta com círculo e círculo com círculo, em `src/CncStudio.Core/Cam/Contour.cs`.
- Cruzamento do próprio contorno: por amostragem de 0,005 mm, não exato.
- Reta com triângulo: para clique no 3D (`MeshFeatures.PickTriangle`).
- Malha com plano: `WallSection` (Z constante) e `LatheRevolution` (meridiano).
- Superfície com superfície: ausente.

## Peça de torno a partir do 3D
`LatheRevolution.FromMesh` (`src/CncStudio.Core/Cam/LatheRevolution.cs`): acha o eixo X, Y ou Z, corta em alguns meridianos, fica com o corte da maioria e ajusta retas e arcos com 0,01 mm. Testes: `Torno3D01Tests.ArquivoT1StlDaOMesmoPerfilDoDxf`, `RessaltoForaDoEixoViraAvisoEOCorteFogeDele`. Eixo inclinado não é aceito.

## Tolerâncias e precisão

| Onde | Valor (mm, salvo indicação) | Papel |
|---|---|---|
| `src/CncStudio.Core/Cam/Contour.cs:15` | 1e-7 | igualdade no deslocamento |
| `Contour.IsClosed` | 1e-4 | contorno fechado |
| `src/CncStudio.Core/Cam/DxfImporter.cs:49` | 1e-3 | juntar pontas |
| `StepMeshReader.cs:30` | 0,05 e 0,2 rad | malha do STEP |
| `src/CncStudio.Core/Cam/StepCorners.cs:14-20` | 0,01 / 0,02 / 0,06 | refazer arcos |
| `src/CncStudio.Core/Cam/PocketRings.cs:37` | 0,05 | sobra de anel |
| `src/CncStudio.Core/Cam/PocketOpenSides.cs:20,23` | 0,3 e 0,01 | sonda do lado aberto |
| `src/CncStudio.Core/Cam/Surface3D.cs` `SampleStep` | 0,5 | amostras 3D |
| `src/CncStudio.Core/Cam3D/LoopPath.cs:11` | 0,005 | corda das voltas |
| `src/CncStudio.Core/Cam3D/SurfaceFollowPass.cs:17` | 0,01 | corda da passada na superfície |
| `src/CncStudio.Core/Cam/LatheRevolution.cs:27` | 0,01 | retas e arcos do torno |
| `CamPost`, `LathePost` | 0,001 | arredondamento do programa |

Contas em `double`. O risco não está na precisão do número e sim na **falta de uma tolerância única** entre importar, deslocar e escrever.

## Ideias para o TO-BE
- Limpeza do contorno na importação: unir trechos menores que 0,001 mm e corrigir tangência antes de deslocar.
- Pós que nunca escreve arco com início igual ao fim, a não ser que o arco seja uma volta inteira de verdade.
- Escolher a finura da malha do STEP pela tolerância pedida.
- Guardar o B-Rep para diâmetro exato, plano inclinado e fluxo de curva.

## Questões pendentes
- STL com normais viradas no percurso 3D: o drop-cutter usa o lado de cima do triângulo (`src/CncStudio.Core/Cam3D/DropCutter.cs:187-190`), mas o efeito no reconhecimento de faces não foi medido.
- Não foi medido se arcos refeitos por `StepCorners` podem cair no defeito A1.
- Peça STEP real grande: tempo e memória não medidos.
