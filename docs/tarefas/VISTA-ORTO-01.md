# Ficha VISTA-ORTO-01: vistas Frontal, Superior e Lateral sem perspectiva no 3D
Tamanho: P · Modelo: Sonnet
Base: origin/dev em 703f369 · Ramo: ajuste-VISTA-ORTO-01 · Pasta: C:\Projetos\_worktrees\VISTA-ORTO-01
Objetivo: no 3D do Code web, só a vista ISO fica em perspectiva e pode girar; Frontal, Superior, Lateral (e "de frente para o eixo rotativo") usam projeção ortográfica, com cara de 2D mas com o material sombreado, a meia seção, as cores e a placa, sem girar.
Ler: @src/CncStudio.Web/wwwroot/scene3d.js (`applyOrbit`, `attachGestures`, `setCamera`, câmera na criação da vista ~linha 30) · @src/CncStudio.Web/MainView.axaml.cs (`SetMillView`) · @src/CncStudio.Web/Scene3DView.cs (`SetCamera`, ~linha 477)
Pode mexer: src/CncStudio.Web/wwwroot/scene3d.js · src/CncStudio.Web/Scene3DView.cs e MainView*.cs só para passar "ortográfica sim/não" à vista · testes novos em tests/CncStudio.Core.Tests, se algo do Core for tocado
Não pode mexer: desktop (src/CncStudio.App); `SceneCamera` do Core (as vistas continuam com o mesmo alvo, distância, azimute e elevação); simulação; 2D; account.js, manifest.webmanifest, service-worker.js, PlatformModules.cs
Testes autorizados a mudar: nenhum.

## Diagnóstico (dev 703f369, 18/12)
O 3D da web tem uma câmera só, `THREE.PerspectiveCamera(35°)`. As vistas Frontal, Superior e Lateral só mudam azimute e elevação; por isso a peça "foge" para o fundo e os passes saem em diagonal (print do Igor de 17/12, T1 na vista frontal). Um dedo sempre gira, em qualquer vista.

## Decisões do Igor (17/12)
- 3D em perspectiva só na ISO; nas outras vistas, desenho ortográfico com o material.
- **Girar só na ISO.** Nas outras vistas o gesto de girar não existe: um dedo (ou botão esquerdo) desloca, dois dedos e a roda aproximam.

## Fatias
**S1 · Câmera ortográfica nas vistas planas.** `setCamera` ganha "ortho" (o C# manda true para Top, Front, Side e Axis; false para ISO). A vista mantém as duas câmeras (`PerspectiveCamera` e `OrthographicCamera`) e desenha com a da vez. O enquadramento da ortográfica sai da mesma órbita: meia altura = `distance × tan(fov/2)` (o mesmo tamanho na tela que a perspectiva tem no alvo, então "Ajustar", trocar de vista e a câmera guardada continuam valendo sem mudar o Core). Zoom (roda e pinça) muda essa meia altura pela mesma `distance`; o deslocamento usa a mesma escala. A câmera ortográfica fica bem longe do alvo, ao longo da direção da vista, com `near`/`far` que cobrem a peça inteira e a placa (não cortar o material ao aproximar). A luz segue a mesma regra de hoje.

**S2 · Girar só na ISO.** Em `attachGestures`: com "ortho", um dedo / botão esquerdo **desloca** em vez de girar; dois dedos e a roda continuam aproximando e deslocando. Na ISO, nada muda. Tocar ISO volta à perspectiva com a órbita de sempre.

**S3 · Conferência.** Fotos T1 e F1 em Frontal, Superior, Lateral e ISO, antes e depois, no celular 412×915 e no PC 1280×720 (material completo com `cc.step = fim`). Na T1 frontal: passes retos e paralelos ao eixo e diâmetros na escala (conferir com as Cotas). Conferir: Ajustar em cada vista, pinça e roda, deslocar com um dedo, trocar de vista e voltar, ferramenta e balão da barra durante o arrasto. Suíte do Core uma vez mais o teste mestre (só se o Core foi tocado; senão, dizer na Volta).

Pronto quando (o Igor no celular e no PC, prévia dev):
1. Na T1, a vista Frontal mostra o perfil sem perspectiva: passes retos, peça sem "fugir" para o fundo.
2. Nas vistas Frontal, Superior e Lateral, arrastar com um dedo desloca a imagem e não gira.
3. Na ISO, continua girando como hoje.
4. Ajustar e o zoom funcionam em todas as vistas.

Decisões técnicas desta ficha: enquadramento da ortográfica derivado da órbita existente (sem mudar o Core); a vista "de frente para o eixo rotativo" conta como vista plana.
**A definir (Igor):** nenhuma.

## Imagens de referência
Nenhum botão ou painel muda; só o jeito de desenhar. Em vez de imagem antes, a S3 entrega fotos antes/depois para o Igor aprovar no PR.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Fotos do celular em 412×915 (em pé) e 915×412 (deitado). Peças-teste T1 e F1 no fim.
- Volta em `docs/tarefas/VISTA-ORTO-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir (toque real no celular), testes alterados, decisões pendentes.
