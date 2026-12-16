# Volta CODE-ROSCA-02: simulação da rosca pelo perfil de 60° e avisos do suporte de rosca

Ficha: `docs/tarefas/CODE-ROSCA-02.md` (aprovada pelo Igor em 16/12, com a imagem `code-rosca-02/referencia-rosca-02.png`).

## O que mudou, por fatia
- **S1** `Move.Lead`: passo da rosca (mm/rot) gravado em todo passe de rosca (G32, G76, G92, Siemens G33 e CYCLE97), pelo único ponto que cria esses movimentos (`AddThreadLine`). Os outros movimentos têm 0. Nenhum G-code muda.
- **S2** `TurningStock.CutThread`: dente de 60° em V em cada Z = início do movimento + k·passo dentro do trecho; o raio da fatia é o da ponta no dente mais perto mais distância·√3, até a altura do dente (1,5). A rosca externa baixa o externo e a interna abre o furo. Passo menor que 4 fatias: corta liso como antes. `CutSpec.ThreadTooth/ThreadInternal` só nas ferramentas de rosca; ferramenta que não é de rosca fazendo G76 corta como antes.
- **S3** `TurningChecks`: a conferência do suporte da CODE-TORNO-01 agora vale também para a rosca quando o suporte é conhecido (código da lista ou medida digitada): cabeça, cabo e barra do desenho real. O aviso novo é "Furo ØX menor que o Dmin Y da barra Z (Tn)" (rosca interna, furo antes do 1º passe). Ele aparece no botão ⚠ da web ("N rosca") e do .exe, e no Validar do CAM. O suporte de rosca entra no aviso "Suporte encosta no material", que já existia, e não ganhou um texto próprio.
- **S4** T1: a M30×1,5 da T4 (SER2525M16) sai com os dentes. Não aparece nenhum aviso novo (nem suporte, nem Dmin). F1 é de fresa e não muda.

## Conferido
- Suíte do Core no portão de cada fatia: S1 2739, S2 2745, S3 2751 verdes (2 pulados de sempre), com o teste mestre (8 G-codes) dentro.
- S4: filtro CodeRosca02 + CamJobGolden + T1: 67 verdes.
- Testes novos (`CodeRosca02Tests`, 19): passo em G76/G92/G32/G33/CYCLE97; dentes externos (raiz, crista, flanco 60°); interna; passo fino liso; ferramenta não-rosca lisa; aos poucos = de uma vez; Dmin com aviso e sem aviso; Dmin digitado; sem suporte nada; barra encosta no furo estreito; cabeça bate no ressalto do lado da face; T1.
- Builds: Core, App (.exe) e Web compilam sem aviso.
- Foto: `code-rosca-02/fotos/s4-t1-rosca.png` (perfil simulado da T1, desenhado a partir do Core).

## Não deu para conferir
- A tela de verdade da web e do .exe (2D/3D da rosca e botão ⚠): a foto é do perfil do Core, não da tela. O Igor confere no celular, e no .exe quando voltar ao PC.
- O 3D mostra anéis: a hélice não é desenhada (decisão da ficha).

## Testes alterados
Nenhum.

## Decisões pendentes
- Com a cabeça do suporte para o lado da face (imagem v3 da CODE-ROSCA-01), o aviso aparece quando há ressalto maior do lado da face, como no teste. Se o Igor rosqueia normalmente na direção da placa, está certo.
