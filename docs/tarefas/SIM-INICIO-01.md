# Ficha SIM-INICIO-01: início da simulação no Code web
Tamanho: G (mexe na simulação do Core, como opção) · Modelo: Opus
Base: origin/dev em 74730cf · Ramo: claude/project-thread-augq2o (sessão na nuvem)
Objetivo: no Code web, a ferramenta do torno começa no primeiro ponto do programa (não encostada na peça) e a simulação não roda sozinha ao abrir o Code ou voltar para a simulação.
Ler: @src/CncStudio.Web/MainView.Sim3D.cs @src/CncStudio.Core/Execution/MachineExecutor.cs
Pode mexer: src/CncStudio.Web/MainView*.cs, src/CncStudio.Core/Execution/MachineSettings.cs e MachineExecutor.cs (só a opção nova), testes novos
Não pode mexer: comportamento do desktop e dos testes existentes (a opção nova vem desligada)
Testes autorizados a mudar: nenhum
Pronto quando (o Igor na prévia web):
1. Abrir um programa de torno e ir ao início: a ferramenta aparece no primeiro ponto programado (ex.: X52 Z2), fora da barra.
2. Abrir o Code com o 3D ligado: a peça aparece parada no passo em que estava; nada corta sem dar play.
3. Trocar 2D/3D ou voltar do Setup: a simulação continua no mesmo passo, pausada.
Decisões já tomadas: pedido do Igor em 07/12 (thread "Corrigir início da simulação no Code web"). Nada suposto: o programa não diz onde a ferramenta está antes do primeiro movimento, então ela aparece no primeiro ponto que ele manda, em vez de sair do zero da peça.
