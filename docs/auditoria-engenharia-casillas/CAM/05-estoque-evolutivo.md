# 05. Estoque evolutivo no CAM

Commit auditado: 0d5765b

Estratégias e parâmetros: ver os documentos 02 e 03 desta pasta. Algoritmos de remoção: [CODE/remocao-material.md](../CODE/remocao-material.md).

## Resposta curta

**Por padrão, cada operação é calculada sozinha.** O bruto que a anterior deixou só entra no cálculo da trajetória em três opções da fresa: resto 2D, resto 3D e "começar no material". No torno, o bruto simulado nunca entra no cálculo. No restante, o estoque evolutivo serve para mostrar e validar.

## Prova

`CamJobBuilder.BuildOperations` (`src/CncStudio.Core/Cam/CamJob.cs:437-447`) gera cada operação com `BuildOne(job, s, machine)`, sem receber bruto. `CamStockTimeline.Compute` chama primeiro esse método (`src/CncStudio.Core/Cam/CamStockTimeline.cs:246`) e depois regenera só os três casos (`:276`, `:281`, `:296`).

Prova rodada (`cam`): bolsão 60 × 40 com Ø6, sozinho e depois de uma Ø20 que já abriu o mesmo bolsão.

| Bolsão da Ø6 | Sozinha | Depois da Ø20 | Conclusão |
|---|---|---|---|
| Anéis | 93 mov., 1.356,0 mm | Idêntico | Independente |
| Zigue-zague | 123 mov., 1.370,8 mm | Idêntico | Independente |
| Paralelo | 93 mov., 1.358,7 mm | Idêntico | Independente |
| Espiral | 637 mov., 1.451,9 mm | Idêntico | Independente |
| Adaptativo | 2.508 mov., 4.332,8 mm | Idêntico | Independente |
| Adaptativo com "resto" | Erro: não há lado limpo | 152 mov., 674,2 mm | **Usa o bruto** |

"Idêntico" compara tipo, X, Y e Z de todos os movimentos, com 3 casas.

## Operação por operação

| Operação | Recebe o bruto da anterior no cálculo? | Onde |
|---|---|---|
| Faceamento, Contorno, Bolsão | Não. Com "começar no material", só a altura de início | `CamStockTimeline.cs:384-423`, `CamStockStart.cs:28` |
| Adaptativo | Não. Tem uma grade própria, só para dentro da operação | `Adaptive.cs:715` |
| Resto 2D (adaptativo com `Rest`) | **Sim**, pelo mapa de alturas | `CamStockTimeline.cs:276-280`, `429-451`; `RestStock.cs` |
| Superfícies 3D | Não | `CamJob.cs:437-447` |
| Resto 3D (`Surface3D.Rest`) | **Sim**, pela sobra da operação de origem | `CamStockTimeline.cs:281-286`, `457-508` |
| Furação, Chanfro, Texto | Não | `CamStockStart.cs:28` |
| Face girada (3+2) | Não. Resto recusa com motivo | `CamVoxel01Tests.Resto_em_face_girada_ainda_nao_vale_e_diz_o_motivo` |
| Torno, todas | Não | `LatheJob.cs:379` |
| Torno, "Só o resto" | Não usa bruto simulado. É **geométrico**: o que o ângulo da pastilha anterior não alcança | `LatheRest.cs:28`, `LatheJob.cs:505-508` |

### "Começar no material"

Desce o topo até o ponto **mais alto** do material em toda a área. Folga: `1 mm + célula`. Nunca sobe. Funciona depois de um faceamento (`CamStockStartTests.Bolsao_depois_do_faceamento_parte_no_material`). Depois de outro bolsão, o canto que sobrou segura o topo: na prova `cam2` os níveis ficaram -3, -6 e -9 com a opção ligada ou não (B7).

## Representação

| Estoque | Fresa | Torno |
|---|---|---|
| Inicial | Bloco por sobras, cilindro ou tubo. **Bruto em STEP não gera estado** (`CamStockTimelineTests.Bruto_STEP_fica_sem_estado`) | Barra ou tubo |
| Intermediário | Cópia do mapa ou dos voxels depois de cada operação (`CamStockState`) | Cópia do perfil, só para desenho (`LatheStockTimeline.cs:20-62`) |
| Residual | `CamLeftover`: dono de cada célula, volume e altura | Alcance da pastilha (`LatheRest`) |
| Comparação com a peça | `CamStockCompare`: vista de cima, tolerância de uma célula | Não há comparação peça × bruto equivalente na busca |

```mermaid
flowchart LR
    A["Operações geradas sozinhas"] --> B["Operação i: G-code próprio"]
    S0["Bruto depois da i-1"] --> C["Simulação da operação i"]
    B --> C
    C --> S1["Bruto depois da i"]
    S0 -. "só resto 2D, resto 3D e começar no material" .-> B
    S1 --> V["Mostrar e validar"]
```

O bruto simulado sai do **G-code de cada operação**, passado pelo pós e pelo interpretador. Não sai da trajetória interna.

## Mostrar e validar x calcular

| Uso | Efeito no G-code |
|---|---|
| Ver antes e depois, "Ver sobra", peça × bruto | Nenhum |
| G00 no material, porta-ferramenta, parede acima do corte | Nenhum: só aviso |
| Resto 2D, resto 3D | Define onde corta |
| Começar no material | Define o topo e o número de passes |

## Falhas e limites

- Se uma operação não gera, as seguintes ficam sem estado (`CamStockTimeline.cs:260-265`).
- Resto exige forma conhecida de todas as ferramentas anteriores. Recusar é a escolha segura.
- A comparação é vista de cima: não vê rebaixo. A tolerância é a célula.
- A primeira descida de cada operação não é conferida contra o bruto (B1).

## Classificação

| Função | Classificação | Prova |
|---|---|---|
| Bruto por operação, fresa | Validada | `CamStockTimelineTests.Bruto_depois_da_ultima_igual_ao_programa_inteiro` |
| Resto 2D | Validada | `CamResto01Tests` (7); prova `cam` |
| Resto 3D | Validada | `CamResto3D01Tests` (8), `CamResto3D01F1Tests` (2) |
| Começar no material | Parcial | `CamStockStartTests` (11); B7 |
| Peça × bruto | Validada, vista de cima | `CamStockCompareTests` (15) |
| Sobra | Validada | `CamSobra01Tests` (11) |
| "Só o resto" do torno | Validada como geometria | `TornoResto01Tests.So_o_resto_corta_so_a_faixa_do_rebaixo` |
| Resto em face girada, bruto STEP | Ausente | Testes citados acima |

## Ideia para o TO-BE

- Passar o bruto a qualquer operação, com escolha explícita.
- Medir o topo por região, não pelo ponto mais alto da área.

## Questões pendentes

- Precisão do resto com peça grande, em que a célula cresce junto.
- As operações 3D não entraram na prova sozinha x depois; a conclusão delas vem da leitura do código.
