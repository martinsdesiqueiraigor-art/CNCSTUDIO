using Avalonia.Controls;
using Avalonia.Media;

namespace CncStudio.App.Modules;

/// <summary>
/// Identidade visual do CAM (UI-01, aprovada pelo Igor em 19/11): todas as cores das telas do Trabalho fresa e torno vêm daqui,
/// no código (string ou pincel) e no XAML (<c>{x:Static modules:CamColors.BgBrush}</c>). O CAM é sempre escuro.
/// Regra das cores: laranja = ação e item ativo; azul = seleção e geometria; amarelo = pendência; verde = pronto; vermelho = erro.
/// Fontes: Inter na interface (pacote Avalonia.Fonts.Inter) e mono do sistema nos números de código.
/// </summary>
public static class CamColors
{
    // fundos, do mais escuro ao mais claro
    public const string Chrome = "#111316";
    public const string Bg = "#16181C";
    public const string Panel = "#1B1D22";
    public const string Band = "#202329";
    public const string Card = "#23262C";
    public const string Input = "#141619";
    public const string Viewport = "#1E2025";

    // bordas
    public const string Border = "#2C3037";
    public const string BorderStrong = "#3A3F47";

    // texto
    public const string Text = "#E6E8EB";
    public const string Muted = "#9AA3AE";
    public const string Faint = "#8A929C";

    // ação e item ativo (laranja)
    public const string Accent = "#F08A24";
    public const string AccentText = "#F5A55A";
    public const string AccentBg = "#2E2418";

    // seleção (azul)
    public const string Select = "#4C9BE8";
    public const string SelectBg = "#23303F";
    public const string SelectHover = "#2A3A4C";

    // estados
    public const string Pending = "#E0B040";
    public const string PendingText = "#F0D9A0";
    public const string PendingBg = "#2A2619";
    public const string Ok = "#3DBE6A";
    public const string Error = "#E05555";
    public const string ErrorText = "#FF8A80";

    /// <summary>
    /// Cores das operações na árvore e no 3D: as dez do exemplo do Igor (23/12), na ordem de tipos que o Core usa
    /// (<see cref="Core.Cam.CamOperationGroups.AssignColors"/>). A partir da décima primeira operação elas se repetem.
    /// </summary>
    public static readonly IReadOnlyList<uint> OperationColors =
        [0x10B981, 0x2563EB, 0x06B6D4, 0xF59E0B, 0xEF4444, 0x8B5CF6, 0xEAB308, 0xEC4899, 0x0D9488, 0x84CC16];

    /// <summary>Cor da peça no 3D do Trabalho fresa, por baixo das cores das operações (exemplo do Igor, 23/12).</summary>
    public const uint PartBase = 0x8E99A8;

    /// <summary>CAM-GEOM-01: geometria sob o mouse.</summary>
    public const uint Hover = 0xEAF6FF;

    /// <summary>CAM-GEOM-01: geometria escolhida e, no torno, o que fica fora do centro de giro (violeta).</summary>
    public const uint Chosen = 0xFF9F1C, NotTurned = 0x8B6FD8, Measured = 0x4C9BE8;

    /// <summary>CAM-SOBRA-01, vista "Ver sobra": sobra, contorno dela e sobremetal programado (imagem aprovada, 24/12).</summary>
    public const uint Leftover = 0xFF1FD0, LeftoverEdge = 0xFF8CF0, ProgrammedStock = 0xC9B27A;

    /// <summary>Corte da peça aberta no 3D do Trabalho torno: a mesma cor, mais escura.</summary>
    public const uint PartSection = 0x5B6472;

    /// <summary>Cor número <paramref name="index"/> (CAM-ARVORE-01: o número fica na operação e não muda quando ela troca de lugar).</summary>
    public static uint OperationColor(int index) => OperationColors[index % OperationColors.Count];

    /// <summary>Fonte da interface do CAM (Inter embutida; cai na fonte do sistema se faltar).</summary>
    public static readonly FontFamily UiFont = new("fonts:Inter#Inter, $Default");

    public static readonly IBrush ChromeBrush = Brush.Parse(Chrome);
    public static readonly IBrush BgBrush = Brush.Parse(Bg);
    public static readonly IBrush PanelBrush = Brush.Parse(Panel);
    public static readonly IBrush BandBrush = Brush.Parse(Band);
    public static readonly IBrush CardBrush = Brush.Parse(Card);
    public static readonly IBrush InputBrush = Brush.Parse(Input);
    public static readonly IBrush ViewportBrush = Brush.Parse(Viewport);
    public static readonly IBrush BorderBrush = Brush.Parse(Border);
    public static readonly IBrush BorderStrongBrush = Brush.Parse(BorderStrong);
    public static readonly IBrush TextBrush = Brush.Parse(Text);
    public static readonly IBrush MutedBrush = Brush.Parse(Muted);
    public static readonly IBrush NotTurnedBrush = new SolidColorBrush(NotTurned | 0xFF000000);
    public static readonly IBrush NotTurnedBackBrush = Brush.Parse("#2A2440");
    public static readonly IBrush NotTurnedTextBrush = Brush.Parse("#B79CF5");
    public static readonly IBrush AccentBrush = Brush.Parse(Accent);
    public static readonly IBrush AccentTextBrush = Brush.Parse(AccentText);
    public static readonly IBrush AccentBgBrush = Brush.Parse(AccentBg);
    public static readonly IBrush SelectBrush = Brush.Parse(Select);
    public static readonly IBrush SelectBgBrush = Brush.Parse(SelectBg);
    public static readonly IBrush SelectHoverBrush = Brush.Parse(SelectHover);
    public static readonly IBrush PendingBrush = Brush.Parse(Pending);
    public static readonly IBrush PendingTextBrush = Brush.Parse(PendingText);
    public static readonly IBrush PendingBgBrush = Brush.Parse(PendingBg);
    public static readonly IBrush OkBrush = Brush.Parse(Ok);
    public static readonly IBrush ErrorTextBrush = Brush.Parse(ErrorText);

    /// <summary>CAM-GEOM-01: quadradinho da geometria escolhida (o laranja do 3D) e da que está sob o mouse.</summary>
    public static readonly IBrush ChosenBrush = Brush.Parse("#FF9F1C");
    public static readonly IBrush HoverBrush = Brush.Parse("#EAF6FF");
    public static readonly IBrush IdleBrush = Brush.Parse("#59616C");

    public static readonly Color SelectBgColor = Color.Parse(SelectBg);
    public static readonly Color SelectHoverColor = Color.Parse(SelectHover);
    public static readonly Color AccentColor = Color.Parse(Accent);
    public static readonly Color AccentBgColor = Color.Parse(AccentBg);
    public static readonly Color SelectColor = Color.Parse(Select);
    public static readonly Color PanelColor = Color.Parse(Panel);
    public static readonly Color BgColor = Color.Parse(Bg);
    public static readonly Color BorderColor = Color.Parse(Border);

    /// <summary>Botões, caixas e listas do Fluent com a paleta do CAM (cinza-grafite; laranja no botão ligado).</summary>
    public static void ApplyControls(IResourceDictionary r)
    {
        r["ButtonBackground"] = CardBrush;
        r["ButtonBackgroundPointerOver"] = SelectHoverBrush;
        r["ButtonBackgroundPressed"] = SelectBgBrush;
        r["ButtonBorderBrush"] = BorderStrongBrush;
        r["ButtonBorderBrushPointerOver"] = SelectBrush;
        r["ButtonForeground"] = TextBrush;
        r["ButtonForegroundPointerOver"] = TextBrush;
        r["ButtonBackgroundDisabled"] = PanelBrush;
        r["ButtonBorderBrushDisabled"] = BorderBrush;
        r["ButtonForegroundDisabled"] = Brush.Parse(Faint);
        r["ToggleButtonBackground"] = CardBrush;
        r["ToggleButtonBackgroundPointerOver"] = SelectHoverBrush;
        r["ToggleButtonBorderBrush"] = BorderStrongBrush;
        r["ToggleButtonForeground"] = TextBrush;
        r["ToggleButtonBackgroundChecked"] = AccentBgBrush;
        r["ToggleButtonBackgroundCheckedPointerOver"] = AccentBgBrush;
        r["ToggleButtonBackgroundCheckedPressed"] = AccentBgBrush;
        r["ToggleButtonBorderBrushChecked"] = AccentBrush;
        r["ToggleButtonBorderBrushCheckedPointerOver"] = AccentBrush;
        r["ToggleButtonForegroundChecked"] = AccentTextBrush;
        r["ToggleButtonForegroundCheckedPointerOver"] = AccentTextBrush;
        r["TextControlBackground"] = InputBrush;
        r["TextControlBackgroundPointerOver"] = InputBrush;
        r["TextControlBorderBrush"] = BorderStrongBrush;
        r["ComboBoxBackground"] = InputBrush;
        r["ComboBoxBackgroundPointerOver"] = InputBrush;
        r["ComboBoxBorderBrush"] = BorderStrongBrush;
    }
}
