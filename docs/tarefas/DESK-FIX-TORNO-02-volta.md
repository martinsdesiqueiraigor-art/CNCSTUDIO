# DESK-FIX-TORNO-02: Volta (Ø do torno e nota das Estatísticas)

**O que mudou** (só `StatisticsPanel.axaml.cs`):
- Detalhes por ferramenta, no torno: a coluna "Ø (mm)" vira "Geometria" e mostra o cadastro da ferramenta (broca e macho com Ø); sem cadastro, "—". Antes aparecia um Ø de fresa (T1 20, T7 0,1). Na fresa nada muda.
- Nota do "Rápido considerado": aponta para Config. → Configuração da máquina → Programa.

**Conferido:** build Release do App sem erro.

**Não conferido:** tela no .exe (depois da Prévia deste PR).

**Testes:** nenhum alterado ou novo (só tela; o Core não mudou).

**Pendente:** `GCodeHelp.cs` (Core), na explicação do G54, ainda cita "Máquina → Ferramentas e zeros de peça".
