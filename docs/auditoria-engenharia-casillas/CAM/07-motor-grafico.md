# 07. Motor gráfico

Commit auditado: 0d5765b

## Tecnologia

| Vista | Desktop | Web |
|---|---|---|
| 3D | OpenGL num `OpenGlControlBase` do Avalonia 11.3.22 (`src/CncStudio.App/Graphics/GlSceneView.cs:17`), shaders GLSL 330 ou ES 300 | three.js r169 sobre WebGL (`src/CncStudio.Web/wwwroot/scene3d.js`) |
| 3D sem placa | Desenho por CPU: `MillSolidRenderer`, `LatheSolidRenderer` | Não encontrado |
| 2D | `DrawingContext` do Avalonia (`GraphicsView.cs:222`) | `BackplotView.cs`, também pelo Avalonia |

O desenho 2D usa a API do Avalonia, que por baixo usa Skia. O código do projeto não chama o Skia direto nessas vistas.

## Cálculo separado do desenho

| Cálculo (Core) | Apresentação (App e Web) |
|---|---|
| Trajetória, material e colisões | Envio às placas e ordem de desenho |
| Malhas, normais, arestas e cores (`Scene/`) | Shaders e luz |
| Câmera: ângulos, enquadramento e matrizes (`SceneCamera.cs`) | Mouse, toque e roda |
| Escolha de face por raio (`Cam3D/MeshFeatures.cs:449`) | Raio do clique (`GlSceneView.cs:983`) |

O Core não conhece OpenGL nem three.js, e a cena é a mesma nas duas telas. A câmera é a exceção: a convenção do `SceneCamera` foi reescrita em `scene3d.js:91-118`.

## Pipeline

```mermaid
flowchart LR
    A["Simulador"] --> B["Malha por blocos"]
    B --> C["SimulationScene.Refresh"]
    C --> D["SceneSnapshot com versão por malha"]
    D --> E["GlSceneView: envia só o que mudou"]
    D --> F["Scene3DView: setMesh, setLines"]
    F --> G["three.js"]
```

Ordem no desktop (`RenderScene`, `GlSceneView.cs:461`): opacos, transparentes sem gravar profundidade, linhas. O antisserrilhado é de 4 amostras, com volta ao desenho direto se falhar (`:298-433`).

## Malhas

| Malha | Como é feita |
|---|---|
| Material da fresa | Blocos de 32 × 32 células. O contorno é alisado por marching squares (`HeightMapContour.cs:7-22`) |
| Material em voxel | Só faces expostas, juntadas em fileiras |
| Torno | Perfil girado, com corte de um quarto |
| Ferramenta, porta, morsa, placa | Geometria montada em `SceneMeshes.cs` |

**Cuidado:** o contorno liso é aparência. Um furo redondo na tela não prova medida; o erro é o da grade ([remocao-material](../CODE/remocao-material.md)).

## Câmera, luz e seleção

- Perspectiva de 35° na vista ISO. Topo, Frente e Lado são ortográficas na web e no gráfico do Code no desktop (`GlSceneView.cs:210`); o Core tem as duas matrizes (`SceneCamera.cs:148`, `:171`).
- Luz: hemisférica mais uma principal que acompanha a câmera. O desktop imita o material padrão do three.js no shader (`GlSceneView.cs:818-859`).
- Seleção de face: percorre todos os triângulos (`MeshFeatures.cs:456-477`), sem estrutura de aceleração. O custo cresce com o número de triângulos. Não foi medido.
- Seleção de movimento no 2D: `PathHitTest.NearestMove`.

## Atualização e desempenho

- Cada bloco tem versão; só o que mudou é refeito e enviado.
- Desktop: simulação em fila de fundo e temporizador de 30 ms (`GraphicsPanel.axaml.cs:28`).
- Web: um laço por quadro. A malha do material é renovada no máximo a cada 66 ms na fresa e 100 ms no torno (`MainView.Sim3D.cs:550`). A three.js só desenha quando algo muda (`scene3d.js:78`).
- Se o OpenGL não responde em 3 s, o desktop passa para a CPU (`GraphicsPanel.axaml.cs:900-919`).

Quadros por segundo **não foram medidos**. Os tempos de cálculo estão em [simulacao-cnc](../CODE/simulacao-cnc.md).

## No CAM

`JobSceneView` e `MillJobSceneView` usam o mesmo `GlSceneView`. Mostram bruto, peça, trajetória, sobra e corte além da peça. O comentário da classe ainda diz "SEM remover material" (`MillJobSceneView.cs:19-23`), mas ela mostra o bruto depois de cada operação (B20).

## Classificação

| Função | Classificação | Prova |
|---|---|---|
| Malhas fechadas e com volume certo | Validada | `SimulationSceneTests.DepoisDeCortarAMalhaContinuaFechadaComOVolumeQueSobrou` |
| Atualização parcial | Validada | `SimulationSceneTests.AtualizacaoParcialIgualAMalhaFeitaDoZero` |
| Câmera do Core | Validada | `SimulationSceneTests.AjustarEnquadraACaixaInteiraEmTodasAsVistas` |
| Desenho por CPU | Parcial: a fresa só confere que "desenha algo" | `RenderingTests.TodasAsVistasDaFresaDesenhamAlgo` |
| OpenGL na tela | Não validada | Testes do App abortaram |
| three.js | Não validada | Nenhum teste rodado aqui |

## Ideia para o TO-BE

- Índice espacial (BVH) para a escolha de face em peças grandes.
- Uma câmera só, calculada no Core e enviada como matriz.

## Questões pendentes

- Abrir as telas, medir quadros por segundo e comparar as imagens das duas plataformas.
- Limite prático de triângulos no celular.
