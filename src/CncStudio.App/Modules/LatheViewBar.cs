using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-TORNO-PADRAO-01: botões do Perfil e do 3D do torno, iguais aos do 3D da fresa: o que pintar, a trajetória e os rápidos. Só
/// visualização: não mexe no trabalho nem no programa.
/// </summary>
public sealed class LatheViewBar : WrapPanel
{
    private readonly Button _partChip = MillJobSceneView.Chip();
    private readonly Button _paintChip = MillJobSceneView.Chip();
    private readonly ToggleButton _pathChip = MillJobSceneView.Toggle("Trajetória", "Mostra a trajetória da operação escolhida e das que estão com o olho aceso.");
    private readonly ToggleButton _rapidsChip = MillJobSceneView.Toggle("Rápidos", "");
    private LatheViewOptions _options = LatheViewOptions.Default;
    private bool _syncing;

    public LatheViewBar()
    {
        Orientation = Orientation.Horizontal;
        ItemSpacing = 4;
        LineSpacing = 4;
        Children.Add(_partChip);
        Children.Add(_paintChip);
        Children.Add(_pathChip);
        Children.Add(_rapidsChip);
        foreach (TemplatedControl chip in Children.OfType<TemplatedControl>())
        {
            chip.Padding = new Avalonia.Thickness(7, 3); // em 1280 a faixa cabe numa linha só, ao lado das abas
        }

        _partChip.IsVisible = false;
        _partChip.Flyout = MillJobSceneView.Menu(
            ("Em corte", () => Set(_options with { Part = LathePartDisplay.Section }), () => _options.Part == LathePartDisplay.Section, null),
            ("Inteira", () => Set(_options with { Part = LathePartDisplay.Whole }), () => _options.Part == LathePartDisplay.Whole, null),
            ("Transparente", () => Set(_options with { Part = LathePartDisplay.Transparent }), () => _options.Part == LathePartDisplay.Transparent, null));
        ToolTip.SetTip(_partChip, "Como a peça aparece no 3D. Em corte, um quarto fica aberto para ver o furo.");
        var paint = MillJobSceneView.Menu(
            ("Superfície", () => Set(_options with { RemovedVolume = false }), () => !_options.RemovedVolume, null),
            ("Volume", () => Set(_options with { RemovedVolume = true }), () => _options.RemovedVolume, null),
            ("Só a operação escolhida", () => Set(_options with { PaintAll = false }), () => !_options.PaintAll, null),
            ("Todas as operações", () => Set(_options with { PaintAll = true }), () => _options.PaintAll, null));
        paint.Items.Insert(2, new Separator());
        _paintChip.Flyout = paint;
        ToolTip.SetTip(_paintChip, "O que é pintado: a superfície que a operação deixou ou o volume que ela tirou; só a escolhida ou todas juntas, cada uma na cor dela.");
        _pathChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Path = _pathChip.IsChecked == true });
        _rapidsChip.IsCheckedChanged += (_, _) => FromToggle(o => o with { Rapids = _rapidsChip.IsChecked == true });
        Sync();
    }

    /// <summary>Escolhas em uso (vêm das preferências do app; não vão para o .casillas-job).</summary>
    public LatheViewOptions Options
    {
        get => _options;
        set
        {
            _options = value;
            Sync();
        }
    }

    /// <summary>No 3D aparece também o botão Peça.</summary>
    public bool Show3D
    {
        set => _partChip.IsVisible = value;
    }

    /// <summary>Avisa quando o usuário muda um botão.</summary>
    public event EventHandler<LatheViewOptions>? OptionsChanged;

    private void Set(LatheViewOptions options)
    {
        if (options != _options)
        {
            Options = options;
            OptionsChanged?.Invoke(this, options);
        }
    }

    private void FromToggle(Func<LatheViewOptions, LatheViewOptions> change)
    {
        if (!_syncing)
        {
            Set(change(_options));
        }
    }

    private void Sync()
    {
        _syncing = true;
        _partChip.Content = _options.Part switch { LathePartDisplay.Whole => "Peça inteira", LathePartDisplay.Transparent => "Transparente", _ => "Em corte" } + " ▾";
        _paintChip.Content = "Pintar: " + (_options.PaintAll ? _options.RemovedVolume ? "Todas (vol.)" : "Todas" : _options.RemovedVolume ? "Volume" : "Superfície") + " ▾";
        _pathChip.IsChecked = _options.Path;
        _rapidsChip.IsChecked = _options.Rapids;
        _rapidsChip.IsEnabled = _options.Path;
        ToolTip.SetTip(_rapidsChip, _options.Path ? "Mostra os rápidos G00 (amarelo tracejado)." : "Ligue a Trajetória para ver os rápidos.");
        _syncing = false;
    }
}
