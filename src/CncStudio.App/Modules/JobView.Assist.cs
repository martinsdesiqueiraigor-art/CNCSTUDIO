using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

public partial class JobView
{
    private const string AssistActionId = "assist-analisar";

    private static CamPaletteGroup AssistPaletteGroup => new(
        "assist", "Assist", true,
        [new CamPaletteItem(AssistActionId, "Analisar", "assist", null, default, "Sugere operações do Assist para a fixação ativa sem alterar o que você já editou.") { Action = AssistActionId }]);

    private bool _assistTabActive;
    private bool _assistOnlySelected;
    private bool _assistOnlyNew = true;

    private enum AssistCardDecision { Pending, Accepted, Edited, Rejected }

    private sealed class AssistPreviewCard
    {
        public required string RegionPlace { get; init; }
        public required string Title { get; init; }
        public required string ToolSummary { get; init; }
        public required string Strategy { get; set; }
        public required string Why { get; init; }
        public required string[] Options { get; init; }
        public AssistCardDecision Decision { get; set; } = AssistCardDecision.Pending;
        public bool Expanded { get; set; }
    }

    private readonly List<AssistPreviewCard> _assistCards = [];

    private void InitAssist()
    {
        RightTabAssist.Click += (_, _) => SetRightTab(assist: true);
        RightTabProps.Click += (_, _) => SetRightTab(assist: false);
        AssistApplyButton.Click += (_, _) => Errors.Text = "• Aplicar na fixação atual será ligado na Fatia S3 (via CreatePartBank e ApplyStepPlan).";
        SetRightTab(assist: false);
    }

    private string? AssistWhy() => CamJobInfo.HasPart(_job) ? null : "Abra antes uma peça (STEP, STL ou DXF) para o Assist analisar.";

    private void OpenAssistTab(bool runNow)
    {
        if (_tab != 1) SetTab(1);
        SetRightTab(assist: true);
        if (runNow) BuildAssistPreviewCards();
        RefreshAssistPanel();
    }

    private void SetRightTab(bool assist)
    {
        _assistTabActive = assist;
        AssistPane.IsVisible = assist;
        PropsScroll.IsVisible = !assist;
        PanelFooter.IsVisible = !assist && Pending;
        RightTabAssist.BorderBrush = assist ? CamColors.AccentBrush : Brushes.Transparent;
        RightTabAssist.Foreground = assist ? Brushes.White : CamColors.MutedBrush;
        RightTabProps.BorderBrush = !assist ? CamColors.AccentBrush : Brushes.Transparent;
        RightTabProps.Foreground = !assist ? Brushes.White : CamColors.MutedBrush;
        if (assist) RefreshAssistPanel();
    }

    private void BuildAssistPreviewCards()
    {
        _assistCards.Clear();
        if (!CamJobInfo.HasPart(_job)) return;
        if (_job.RegionNames is { Count: > 0 } regions)
        {
            foreach (var region in regions.Take(6))
            {
                _assistCards.Add(new AssistPreviewCard
                {
                    RegionPlace = region.Place.ToString(),
                    Title = region.Name,
                    ToolSummary = "Fresa do armário · aguardando S2",
                    Strategy = "Sugestão automática",
                    Why = "Região reconhecida na fixação ativa; na S2 o motor preenche ferramenta, Z e avanço.",
                    Options = ["Sugestão automática", "Desbaste + Acabamento", "Não fazer de novo"],
                });
            }
        }
        else
        {
            _assistCards.Add(new AssistPreviewCard
            {
                RegionPlace = "topo",
                Title = "Faceamento do topo",
                ToolSummary = "Fresa do armário · aguardando S2",
                Strategy = "Facear topo",
                Why = "Limpa a face superior antes das cavidades e furos da fixação.",
                Options = ["Facear topo", "Não fazer de novo"],
            });
        }
    }

    private void RefreshAssistPanel()
    {
        if (!_assistTabActive) return;
        AssistPanel.Children.Clear();
        int fixIdx = CamFixtures.Index(_job) + 1;
        int fixTotal = CamFixtures.Count(_job);

        var headerCard = new Border { Classes = { "camcard" }, Margin = new Thickness(0) };
        var headerStack = new StackPanel { Spacing = 8 };
        var titleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        titleRow.Children.Add(new TextBlock { Text = $"Fixação {fixIdx} de {fixTotal}", FontSize = 13, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });

        var analyzeBtn = new Button { Content = "Analisar", Padding = new Thickness(12, 5), MinHeight = 0, FontSize = 12, FontWeight = FontWeight.SemiBold, IsEnabled = CamJobInfo.HasPart(_job) };
        analyzeBtn.Classes.Add("accent");
        analyzeBtn.Click += (_, _) => { BuildAssistPreviewCards(); RefreshAssistPanel(); };
        Grid.SetColumn(analyzeBtn, 1);
        titleRow.Children.Add(analyzeBtn);
        headerStack.Children.Add(titleRow);

        var scopeGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 6 };
        var wholeBtn = MakeScopeChip("Fixação inteira", !_assistOnlySelected, () => { _assistOnlySelected = false; RefreshAssistPanel(); });
        var selBtn = MakeScopeChip("Só selecionadas", _assistOnlySelected, () => { _assistOnlySelected = true; RefreshAssistPanel(); });
        Grid.SetColumn(selBtn, 1);
        scopeGrid.Children.Add(wholeBtn);
        scopeGrid.Children.Add(selBtn);
        headerStack.Children.Add(scopeGrid);

        var onlyNewCheck = new CheckBox { Content = "Analisar só regiões novas (preserva manuais e editadas)", IsChecked = _assistOnlyNew, FontSize = 11.5, MinHeight = 22 };
        onlyNewCheck.IsCheckedChanged += (_, _) => _assistOnlyNew = onlyNewCheck.IsChecked == true;
        headerStack.Children.Add(onlyNewCheck);
        headerCard.Child = headerStack;
        AssistPanel.Children.Add(headerCard);

        if (!CamJobInfo.HasPart(_job) || _assistCards.Count == 0)
        {
            string msg = !CamJobInfo.HasPart(_job)
                ? "Abra uma peça (STEP, STL ou DXF) para o Assist reconhecer as regiões e sugerir operações."
                : "Clique em Analisar para gerar os cartões desta fixação.";
            AssistPanel.Children.Add(new TextBlock { Text = msg, FontSize = 12, Foreground = CamColors.MutedBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6) });
            AssistApplyButton.IsEnabled = false;
            AssistApplyButton.Content = "Aplicar na fixação atual";
            return;
        }

        foreach (AssistPreviewCard card in _assistCards) AssistPanel.Children.Add(BuildAssistCardControl(card));

        var reviewCard = new Border { Classes = { "camcard" }, Margin = new Thickness(0, 2, 0, 0) };
        var reviewStack = new StackPanel { Spacing = 4 };
        reviewStack.Children.Add(new TextBlock { Text = "Revisão do plano", FontSize = 12, FontWeight = FontWeight.SemiBold });
        reviewStack.Children.Add(new TextBlock { Text = "• Ferramentas vêm somente do armário ativo (CreatePartBank).", FontSize = 11.5, Foreground = CamColors.MutedBrush, TextWrapping = TextWrapping.Wrap });
        reviewStack.Children.Add(new TextBlock { Text = "• Batida na morsa: não conferida.", FontSize = 11.5, Foreground = UiKit.Status("pending").Fg, TextWrapping = TextWrapping.Wrap });
        reviewCard.Child = reviewStack;
        AssistPanel.Children.Add(reviewCard);

        int ready = _assistCards.Count(c => c.Decision is AssistCardDecision.Accepted or AssistCardDecision.Edited);
        AssistApplyButton.IsEnabled = ready > 0;
        AssistApplyButton.Content = ready > 0 ? $"Aplicar na fixação atual ({ready})" : "Aplicar na fixação atual";
    }

    private Control BuildAssistCardControl(AssistPreviewCard card)
    {
        bool rejected = card.Decision == AssistCardDecision.Rejected;
        bool accepted = card.Decision is AssistCardDecision.Accepted or AssistCardDecision.Edited;
        var border = new Border { Classes = { "camcard" }, Margin = new Thickness(0), Opacity = rejected ? 0.55 : 1.0, BorderBrush = accepted ? CamColors.AccentBrush : CamColors.BorderStrongBrush };
        var stack = new StackPanel { Spacing = 6 };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        top.Children.Add(new TextBlock { Text = card.Title, FontSize = 12.5, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });

        (string badgeKind, string badgeText) = card.Decision switch
        {
            AssistCardDecision.Accepted => ("ok", "Aceita"),
            AssistCardDecision.Edited => ("pending", "Editada"),
            AssistCardDecision.Rejected => ("bad", "Recusada"),
            _ => ("muted", "Pendente"),
        };
        var badge = UiKit.StateTag((badgeKind, badgeText));
        Grid.SetColumn(badge, 1);
        top.Children.Add(badge);
        stack.Children.Add(top);

        stack.Children.Add(new TextBlock { Text = $"{card.Strategy} · {card.ToolSummary}", FontSize = 11.5, Foreground = CamColors.MutedBrush, TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = "Por quê: " + card.Why, FontSize = 11.5, TextWrapping = TextWrapping.Wrap });

        if (card.Expanded)
        {
            var combo = new ComboBox { ItemsSource = card.Options, SelectedItem = card.Strategy, HorizontalAlignment = HorizontalAlignment.Stretch, FontSize = 12, MinHeight = 26 };
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedItem is string s && s != card.Strategy) { card.Strategy = s; card.Decision = AssistCardDecision.Edited; RefreshAssistPanel(); }
            };
            stack.Children.Add(combo);
        }

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 4 };
        var acceptBtn = MakeCardAction("Aceitar", card.Decision == AssistCardDecision.Accepted, () => { card.Decision = AssistCardDecision.Accepted; RefreshAssistPanel(); });
        var editBtn = MakeCardAction("Editar", card.Expanded || card.Decision == AssistCardDecision.Edited, () => { card.Expanded = !card.Expanded; RefreshAssistPanel(); });
        var rejectBtn = MakeCardAction("Recusar", card.Decision == AssistCardDecision.Rejected, () => { card.Decision = AssistCardDecision.Rejected; RefreshAssistPanel(); });
        Grid.SetColumn(editBtn, 1);
        Grid.SetColumn(rejectBtn, 2);
        actions.Children.Add(acceptBtn);
        actions.Children.Add(editBtn);
        actions.Children.Add(rejectBtn);
        stack.Children.Add(actions);
        border.Child = stack;
        return border;
    }

    private static Button MakeScopeChip(string text, bool active, Action onClick)
    {
        var btn = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(6, 4), MinHeight = 0, FontSize = 11.5, BorderBrush = active ? CamColors.AccentBrush : CamColors.BorderStrongBrush, Background = active ? CamColors.AccentBgBrush : CamColors.InputBrush };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Button MakeCardAction(string text, bool active, Action onClick)
    {
        var btn = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 4), MinHeight = 0, FontSize = 11.5, BorderBrush = active ? CamColors.AccentBrush : CamColors.BorderStrongBrush };
        btn.Click += (_, _) => onClick();
        return btn;
    }
}
