# Volta VISTA-ORTO-01: vistas planas sem perspectiva, girar só na ISO

Ficha: `docs/tarefas/VISTA-ORTO-01.md` (Igor escolheu fazer em 18/12). Fotos: project files `vista-orto-01/fotos/` (em cima antes, embaixo ou à direita depois).

## O que mudou
**S1 · Câmera ortográfica.** `scene3d.js`: a vista tem também uma `OrthographicCamera`; `setCamera` recebe `ortho`. O enquadramento sai da mesma órbita (meia altura = distância × tan(abertura/2)), então Ajustar, zoom (roda e pinça) e deslocar usam os mesmos números de antes. A câmera ortográfica fica atrás do alvo a 4× a maior distância entre a atual e a do último enquadramento, para a peça e a placa não serem cortadas com muito zoom. `Scene3DView.Fit(view)` manda `ortho` = vista diferente de ISO. As cotas usam a câmera da vez.

**S2 · Girar só na ISO.** Em vista plana, um dedo / botão esquerdo desloca em vez de girar; dois dedos e a roda continuam aproximando. Na ISO, igual a antes.

S1 e S2 num commit só (são as mesmas linhas da câmera e dos gestos, conferidas juntas no navegador).

## Conferido (build local, Chromium sem tela, sem conta, barra levada ao fim)
- PC 1280×720, T1 (exemplo do torno com rebaixo e canal): Frente sem perspectiva (passes retos e paralelos), Cima, Lado; arrastar com o mouse na Frente desloca (antes girava); ISO gira igual a antes.
- Celular 412×915: Frente antes/depois.
- Nada do Core mudou: a suíte do Core e o teste mestre não precisaram rodar.

## Não deu para conferir
- Toque real no celular (pinça e um dedo): Playwright usa o mouse.
- F1 (fresa) nas vistas planas: a lógica é a mesma para fresa e torno; não tirei foto da F1.
- Vista "de frente para o eixo rotativo": no 3D ela não muda a câmera (é do 2D), então segue a última vista escolhida.

## Testes alterados
Nenhum.

## Decisões pendentes
Nenhuma.
