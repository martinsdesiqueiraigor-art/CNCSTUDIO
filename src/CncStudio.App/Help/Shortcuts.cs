namespace CncStudio.App.Help;

/// <summary>Um atalho de teclado do Code desktop, como aparece na Ajuda.</summary>
public sealed record Shortcut(string Group, string Keys, string Text);

/// <summary>
/// DESK-FAIXA-01 S4: tabela única dos atalhos do Code desktop, mostrada na Ajuda › Atalhos.
/// Quem muda um atalho no teclado (MainWindow.OnPreviewKeyDown) muda aqui também.
/// </summary>
public static class Shortcuts
{
    public const string Editor = "Editor", Simulation = "Simulação", Window = "Janela";

    public static readonly IReadOnlyList<Shortcut> All =
    [
        new(Editor, "Ctrl+F", "Buscar"),
        new(Editor, "F3", "Próximo (Shift+F3: anterior)"),
        new(Editor, "Ctrl+H", "Substituir"),
        new(Editor, "Ctrl+G", "Ir para linha"),
        new(Editor, "Ctrl+Z", "Desfazer"),
        new(Editor, "Ctrl+Y", "Refazer"),
        new(Editor, "Ctrl + / −", "Fonte maior / menor (Ctrl+0: padrão)"),
        new(Editor, "F1", "Ajuda do código no cursor"),
        new(Editor, "F9", "Ciclos (torno Fanuc)"),
        new(Simulation, "F5", "Play / pausa"),
        new(Simulation, "F6", "Um passo à frente"),
        new(Simulation, "Shift+F6", "Um passo atrás"),
        new(Simulation, "F8", "Próxima ferramenta"),
        new(Simulation, "Shift+F8", "Ferramenta anterior"),
        new(Simulation, "F4", "Recolher o editor"),
        new(Window, "Ctrl+N", "Programa novo"),
        new(Window, "Ctrl+O", "Abrir"),
        new(Window, "Ctrl+S", "Salvar"),
        new(Window, "Ctrl+Shift+S", "Salvar como"),
        new(Window, "Ctrl+W", "Fechar o programa"),
        new(Window, "Ctrl+Tab", "Trocar de programa"),
        new(Window, "F11", "Foco: só código e gráfico"),
        new(Window, "Esc", "Fecha a gaveta / sai do Foco"),
    ];
}
