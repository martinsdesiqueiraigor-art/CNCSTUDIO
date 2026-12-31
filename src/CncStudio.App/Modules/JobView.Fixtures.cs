using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.App.Dialogs;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-FIXACOES-01: várias fixações na tela. O trabalho da tela é sempre a fixação aberta; as outras vão junto nele
/// (<see cref="CamJob.Fixtures"/>). A sobra de cada uma e o programa com todas são calculados fora da tela (<see cref="CamFixtureChain"/>).
/// </summary>
public partial class JobView
{
    private const string ChainPendingTitle = "Código CNC: calculando as fixações…";

    private CamFixtureChain? _chain;
    private string _chainKey = "";
    private (ToolBank? Bank, TriangleMesh? Part) _chainWith;
    private string? _chainProblem;
    private bool _chainPending;
    private CancellationTokenSource? _chainStop;

    /// <summary>Posição escolhida por giro (true) ou clicando na face (false).</summary>
    private bool _placeByTurn;

    /// <summary>Face clicada para posicionar: a normal na posição de agora; e o destino, depois de escolhido.</summary>
    private Point3? _placeFace;
    private FixtureTarget? _placeTarget;
    private int _placeFaceId;

    private bool ManyFixtures => _job.Fixtures is not null;

    /// <summary>Um programa só com todas as fixações (o que Gerar, Copiar e Salvar usam).</summary>
    private bool OneProgram => _job.Fixtures is { Split: false };

    /// <summary>O programa que sai: o de todas as fixações ou, com uma só ou um por fixação, o da aberta.</summary>
    private JobBuild Out => !OneProgram ? _build : _chain?.Whole ?? new JobBuild("", [], [], [_chainProblem ?? "As fixações ainda não foram calculadas"], []);

    /// <summary>Operações prontas no programa que sai.</summary>
    private int ReadyCount => (OneProgram && _chain is { } c ? c.Items.SelectMany(i => i.Build.Items) : _build.Items).Count(x => !x.Skipped && x.Ok);

    private string GenerateLabel => OneProgram ? $"Gerar G-code das {CamFixtures.Count(_job)} fixações" : $"Gerar G-code da fixação {CamFixtures.Index(_job) + 1}";

    /// <summary>Nome do arquivo do programa de uma fixação só.</summary>
    private string AloneBase => ManyFixtures ? $"{FileBase()}-FIX{CamFixtures.Index(_job) + 1}" : FileBase();

    /// <summary>O programa da fixação aberta pode ir ao Code sozinho, mesmo com outra incompleta.</summary>
    private bool CanSendAlone => ManyFixtures && !Pending && !ProgramPending && !DepthBlocked && CabinetErrors().Count == 0 && _build.Ok && _build.Program.Length > 0
        && _warnings.All(w => w.Level != CamWarningLevel.Missing || w.Target?.StartsWith(OpenTarget, StringComparison.Ordinal) == true);

    private CamHandoff HandoffOut(string program) => OneProgram && _chain is { } c ? c.Handoff(program) : CamHandoff.Create(CamFixtures.Alone(_job), program, MachineSource?.Invoke(), ActiveBank);

    /// <summary>A folha de setup é da fixação aberta, e o nome diz qual.</summary>
    private CamJob SheetJob()
    {
        CamJob job = CamFixtures.Alone(_job);
        job.Name = ManyFixtures ? $"{_job.Name} · fixação {CamFixtures.Index(_job) + 1} de {CamFixtures.Count(_job)}" : _job.Name;
        return job;
    }

    // ---------------------------------------------------------------- cálculo

    /// <summary>Refaz as sobras e o programa com todas, fora da tela, quando algo mudou em qualquer fixação.</summary>
    private async void StartChain()
    {
        if (!ManyFixtures)
        {
            _chainStop?.Cancel();
            _chainStop = null;
            _chain = null;
            _chainKey = "";
            _chainPending = false;
            _chainProblem = null;
            return;
        }

        MachineProfile? machine = MachineSource?.Invoke()?.Clone();
        TriangleMesh? raw = _partMesh is { } m && _job.PartStep?.Path == m.Path ? m.Raw : null;
        (ToolBank? Bank, TriangleMesh? Part) with = (ActiveBank, raw);
        string key = CamJobJson.ToJson(_job) + (machine is null ? "" : MachineProfileJson.Serialize(machine));
        if (key == _chainKey && ReferenceEquals(with.Bank, _chainWith.Bank) && ReferenceEquals(with.Part, _chainWith.Part))
        {
            if (!_chainPending)
            {
                TakeLeftover();
            }

            return;
        }

        _chainStop?.Cancel();
        CancellationTokenSource stop = _chainStop = new CancellationTokenSource();
        (_chainKey, _chainWith, _chainPending, _chainProblem) = (key, with, true, null);
        CamJob copy = _job.Copy(); // feita aqui, na tela: o cálculo roda em outra thread
        CamFixtureChain? before = _chain;
        byte[]? file = _partStepFile;
        CamFixtureChain? chain = null;
        string? problem = null;
        try
        {
            await Task.Delay(250, stop.Token); // mudanças seguidas: espera parar
            if (_partReading)
            {
                _chainKey = ""; // a peça ainda está sendo lida: o Refresh do fim da leitura recomeça
                return;
            }

            chain = await Task.Run(() => CamFixtureChain.Compute(copy, machine, with.Bank, raw, one => ReadFineFor(one, file, raw), before, stop.Token), stop.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            problem = "As fixações não foram calculadas: " + e.Message;
        }

        if (!ReferenceEquals(stop, _chainStop))
        {
            return; // mudou de novo no meio
        }

        (_chain, _chainProblem, _chainPending) = (chain, problem, false);
        TakeLeftover();
        // refaz a tela sem tirar do lugar quem está digitando
        string message = Errors.Text ?? "";
        bool typing = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox;
        Refresh(keep: true, props: !typing && !Pending && SelectedOp() is null);
        Errors.Text = message;
    }

    /// <summary>Leituras finas que os acabamentos 3D desta fixação usam, na posição dela.</summary>
    private static CamFinePart? ReadFineFor(CamJob job, byte[]? file, TriangleMesh? raw)
    {
        if (file is null || raw is null || job.PartStep is not { } step)
        {
            return null;
        }

        IReadOnlyList<double> used = CamFinePart.Used(job);
        return used.Aggregate(CamFinePart.Empty, (all, d) => all.With(d, ReadFine(file, raw, step, d), used));
    }

    /// <summary>O bruto da fixação aberta é a sobra calculada da anterior.</summary>
    private void TakeLeftover()
    {
        int index = CamFixtures.Index(_job);
        FixtureResult? before = index > 0 ? _chain?.Items[index - 1] : null;
        if (index > 0 && (_job.StockShape != before?.Next || _job.Carried?.Key != before?.Carried?.Key))
        {
            _job.SetStock(null, before?.Next);
            _job.Carried = before?.Carried;
        }
    }

    // ---------------------------------------------------------------- avisos

    private const string OpenTarget = "openfix:";

    /// <summary>Avisos das outras fixações, quando todas saem no mesmo programa.</summary>
    private IEnumerable<CamWarning> OtherWarnings(IReadOnlyList<CamWarning> own)
    {
        if (!OneProgram || _chainPending)
        {
            yield break;
        }

        int here = CamFixtures.Index(_job);
        bool missing = own.Any(w => w.Level == CamWarningLevel.Missing);
        for (int k = 0; _chain is not null && k < _chain.Items.Count; k++)
        {
            if (k == here)
            {
                continue;
            }

            foreach (CamWarning w in CamFixtureChain.WarningsOf(_job, _chain.Items[k], k, MachineSource?.Invoke()).Where(w => w.Level is not (CamWarningLevel.Ok or CamWarningLevel.Reminder)))
            {
                missing |= w.Level == CamWarningLevel.Missing;
                yield return new CamWarning(w.Level, $"Fixação {k + 1}: {CamWarning.LowerFirst(w.Full)}", OpenTarget + k) { Place = $"Fixação {k + 1}" };
            }
        }

        foreach (string p in CamFixtures.PlanProblems(_job).Where(p => !p.EndsWith("confirme a posição da peça", StringComparison.Ordinal)))
        {
            missing = true;
            yield return new CamWarning(CamWarningLevel.Missing, p, "place") { Place = "Fixações" };
        }

        if (!missing && !Out.Ok)
        {
            foreach (string e in Out.Errors)
            {
                yield return new CamWarning(CamWarningLevel.Missing, e, "place") { Place = "Fixações" };
            }
        }
    }

    // ---------------------------------------------------------------- trocar, criar e apagar

    /// <summary>Mostra outra fixação na tela.</summary>
    private void OpenFixture(int index, int? op = null)
    {
        if (index == CamFixtures.Index(_job) || index >= CamFixtures.Count(_job) || AskFirst(() => OpenFixture(index, op)))
        {
            return;
        }

        Swap(CamFixtures.Open(_job, index), op);
    }

    private void AddFixture()
    {
        if (AskFirst(AddFixture))
        {
            return;
        }

        if (CamFixtures.CannotAdd(_job) is { } why)
        {
            Refresh(keep: true);
            Errors.Text = "• " + why;
            return;
        }

        Swap(CamFixtures.Add(_job), null);
        Errors.Text = $"• Fixação {CamFixtures.Count(_job)} criada na mesma posição da anterior. Ponha a peça como ela vai ficar presa e confirme.";
    }

    private async Task RemoveFixtureAsync()
    {
        if (AskFirst(() => _ = RemoveFixtureAsync()) || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        int count = CamFixtures.Count(_job), ops = _job.Operations.Count;
        var dialog = new ConfirmDialog($"Apagar a fixação {count}" + (ops > 0 ? $" e {(ops == 1 ? "a operação dela" : $"as {ops} operações dela")}" : "") + "? O Desfazer não traz de volta.", ["Apagar", "Cancelar"], defaultButton: 1, cancelButton: 1);
        if (await dialog.AskAsync(owner) == 0 && count == CamFixtures.Count(_job) && CamFixtures.Index(_job) == count - 1)
        {
            Swap(CamFixtures.RemoveLast(_job), null);
        }
    }

    /// <summary>Troca a fixação da tela sem reler a peça do disco e sem mexer no que está salvo.</summary>
    private void Swap(CamJob next, int? op)
    {
        (string Path, TriangleMesh Raw, TriangleMesh Placed)? mesh = _partMesh;
        byte[]? file = _partStepFile;
        string? beside = _partFoundBeside;
        RememberRegions();
        var remembered = _fixtureRegions;
        Fill(next);
        _fixtureRegions = remembered;
        ForgetRemovedFixtures();
        _partFoundBeside = beside;
        (_placeFace, _placeTarget) = (null, null);
        if (mesh is { } m)
        {
            SetPartMesh(m.Path, m.Raw, file);
        }

        Refresh(op: op);
        if (op is null)
        {
            ShowInTree(t => t.Kind == "fixture");
        }
    }

    private void Turn(IReadOnlyList<ModelTurn> turns)
    {
        if (CamFixtures.CannotTurn(_job) is { } why)
        {
            Errors.Text = "• " + why;
            return;
        }

        RememberRegions();
        CamFixtures.SetTurns(_job, turns);
        if (_partMesh is { } m)
        {
            SetPartMesh(m.Path, m.Raw, _partStepFile);
        }

        Refresh(keep: true);
    }

    /// <summary>O clique na peça escolhe a face que vai para o mordente, o apoio ou para cima (e não cria operação).</summary>
    private bool PickPlaceFace(MeshFace? face)
    {
        if (_placeByTurn || Rows.SelectedItem?.Tag is not TreeTag { Kind: "fixture" } || CamFixtures.CannotTurn(_job) is not null || CamFixtures.Place(_job, CamFixtures.Index(_job)).Confirmed)
        {
            return false;
        }

        ClearFaces();
        _partEdges.Clear();
        _placeTarget = null;
        _placeFace = null;
        if (face is not null && (face.Kind is FaceKind.Hole || CamFixtures.PlaceFace([], face.Normal, FixtureTarget.Up) is null))
        {
            Errors.Text = "• Face inclinada ou curva não entra: escolha uma face plana, reta com a peça.";
        }
        else if (face is not null)
        {
            _placeFace = face.Normal;
            _placeFaceId = face.Id;
            _partSelection.Add(face.Id);
            Errors.Text = "";
        }

        ShowPartInScene();
        BuildProps();
        return true;
    }

    /// <summary>Depois de girar, a face escolhida continua em laranja (a malha é a mesma, só virada).</summary>
    private void KeepPlaceFace(MeshFeatures features)
    {
        if (_placeFace is { } normal && _placeTarget is not null && features.Faces.FirstOrDefault(f => f.Id == _placeFaceId) is { } face && face.Normal.DistanceTo(normal) < 0.01)
        {
            _partSelection.Add(face.Id);
        }
    }

    // ---------------------------------------------------------------- árvore

    /// <summary>Linhas das fixações que não estão abertas, com o M00 entre elas. <paramref name="after"/>: as que vêm depois da aberta.</summary>
    private void OtherFixtureRows(bool after)
    {
        int here = CamFixtures.Index(_job), count = CamFixtures.Count(_job);
        IReadOnlyList<CamJob> all = ManyFixtures ? CamFixtures.All(_job) : [];
        for (int k = after ? here + 1 : 0; k < (after ? count : here); k++)
        {
            StopRow(k);
            bool confirmed = CamFixtures.Place(_job, k).Confirmed;
            SetupTree.Items.Add(UiKit.StateItem(CamTree.InfoRow("fixacao", FixtureTitle(all[k], k), "", confirmed ? null : CamFixtures.PlaceMissing, "Clique para abrir esta fixação."), new TreeTag("openfix", k)));
        }

        if (!after)
        {
            StopRow(here);
        }
        else if (_job.PartStep is not null)
        {
            SetupTree.Items.Add(UiKit.StateItem(CamTree.InfoRow("fixacao", "+ Fixação", "", null, CamFixtures.CannotAdd(_job) ?? "Soltar a peça, girar e prender de novo. Começa com o que sobrou da anterior."), new TreeTag("addfix", 0)));
        }
    }

    private static string FixtureTitle(CamJob job, int k) => $"Fixação {k + 1} · {CamJobInfo.WorkOffsetName(job)} · face {k + 1}";

    private void StopRow(int k)
    {
        if (k == 0)
        {
            return;
        }

        string turn = CamFixtures.TurnText(CamFixtures.Place(_job, k).Turns);
        SetupTree.Items.Add(new TreeViewItem
        {
            Header = new TextBlock { Text = (OneProgram ? "M00 · " : "Outro programa · ") + turn, FontSize = 11, Foreground = CamColors.MutedBrush, Margin = new Thickness(20, 0, 0, 0) },
            Tag = new TreeTag("stopfix", k), IsHitTestVisible = false, Focusable = false,
        });
    }

    /// <summary>Operações por fixação: o título de cada uma e, das que não estão abertas, as operações em cinza (o clique abre).</summary>
    private void OtherOperationRows(bool after)
    {
        if (!ManyFixtures)
        {
            return;
        }

        int here = CamFixtures.Index(_job);
        IReadOnlyList<CamJob> all = CamFixtures.All(_job);
        for (int k = after ? here + 1 : 0; k < (after ? all.Count : here + 1); k++)
        {
            Tree.Items.Add(new TreeViewItem
            {
                Header = new TextBlock
                {
                    Text = $"FIXAÇÃO {k + 1} · {CamJobInfo.WorkOffsetName(all[k])}", FontSize = 10.5, Margin = new Thickness(0, 4, 0, 0),
                    Foreground = k == here ? CamColors.AccentTextBrush : CamColors.MutedBrush,
                },
                Tag = new TreeTag("fixhead", k), IsHitTestVisible = false, Focusable = false,
            });
            for (int i = 0; k != here && i < all[k].Operations.Count; i++)
            {
                CamOperationSpec s = all[k].Operations[i];
                DockPanel row = CamTree.InfoRow(OpIcon(s), $"{i + 1} · {(s.Label.Length > 0 ? s.Label : CamJobInfo.KindName(s))}", "", null, $"Clique para abrir a fixação {k + 1} nesta operação.");
                row.Opacity = 0.65;
                Tree.Items.Add(UiKit.StateItem(row, new TreeTag("openop", (k * OpsPerFixture) + i)));
            }
        }
    }

    private const int OpsPerFixture = 100_000;

    /// <summary>Clique numa linha de outra fixação ou no "+ Fixação". True = era uma delas.</summary>
    private bool FixtureRowClicked()
    {
        if (Rows.SelectedItem?.Tag is not TreeTag { Kind: "openfix" or "openop" or "addfix" } tag)
        {
            return false;
        }

        // a árvore é refeita: não pode ser dentro do próprio evento de seleção
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            switch (tag.Kind)
            {
                case "openfix": OpenFixture(tag.Index); break;
                case "openop": OpenFixture(tag.Index / OpsPerFixture, tag.Index % OpsPerFixture); break;
                default: AddFixture(); break;
            }
        });
        return true;
    }

    // ---------------------------------------------------------------- cartão

    /// <summary>Alto do cartão da fixação: um programa ou vários, a posição da peça e o que sobrou da anterior.</summary>
    private void FixtureHead()
    {
        if (_job.PartStep is null)
        {
            return;
        }

        int k = CamFixtures.Index(_job), count = CamFixtures.Count(_job);
        if (ManyFixtures)
        {
            PropsPanel.Children.Add(Caps("PROGRAMA"));
            PropsPanel.Children.Add(Choices(
                Choice("Um programa só", OneProgram, () => SetSplit(false), "Todas as fixações em sequência, com M00 para trocar a posição da peça."),
                Choice("Um por fixação", !OneProgram, () => SetSplit(true), $"Cada fixação sai num programa. Serve quando faltam zeros ({CamJobProgram.WorkOffsetRange(_job.Dialect)}) ou para fazer em lotes.")));
        }

        if (k > 0)
        {
            PropsPanel.Children.Add(Note(OneProgram ? "Antes desta fixação: parar com M00, Z no limite da máquina e mesa na posição de parada do perfil." : "Esta fixação sai num programa separado."));
            PlaceSection();
            PropsPanel.Children.Add(Caps("BRUTO"));
            PropsPanel.Children.Add(Boxed(_chainPending ? $"Calculando o que sobrou da fixação {k}…"
                : CamFixtures.SizeText(_job) is { } size ? $"O que sobrou da fixação {k}: {size}" : $"A sobra da fixação {k} não foi calculada: veja o que falta nela."));
            PropsPanel.Children.Add(Note(CamFixtures.ShapeNote));
        }

        if (ManyFixtures)
        {
            PropsPanel.Children.Add(Note("Você zera na máquina. Morsa, calços e batente: não conferidos."));
            PropsPanel.Children.Add(Note("Enviar ao Code manda só esta fixação." + (OneProgram ? " Para ver a peça virar no M00, abra no Code o programa com todas." : "")));
        }

        string? cannot = CamFixtures.CannotAdd(_job);
        var row = new List<Control> { Choice("+ Fixação", false, cannot is null ? AddFixture : null, cannot ?? "Soltar a peça, girar e prender de novo. Começa com o que sobrou da última.") };
        if (k > 0 && k == count - 1)
        {
            row.Add(Choice("Apagar esta fixação", false, () => _ = RemoveFixtureAsync()));
        }

        PropsPanel.Children.Add(Choices([.. row]));
        if (cannot is not null)
        {
            PropsPanel.Children.Add(Note(cannot));
        }
    }

    private void SetSplit(bool split)
    {
        _job.Fixtures = _job.Fixtures! with { Split = split };
        Refresh(keep: true);
    }

    /// <summary>Posição da peça: clicando na face ou pelo sentido do giro. Os dois mudam a mesma posição.</summary>
    private void PlaceSection()
    {
        FixturePlace place = CamFixtures.Place(_job, CamFixtures.Index(_job));
        PropsPanel.Children.Add(Caps("POSIÇÃO DA PEÇA"));
        PropsPanel.Children.Add(Boxed(CamFixtures.PlaceText(_job, CamFixtures.Index(_job)) + "."));
        if (_propsTarget is not null)
        {
            // na Preparação não há 3D para clicar
            PropsPanel.Children.Add(Choices(Choice("Mudar ou confirmar no 3D", false, () => ShowInTree(t => t.Kind == "fixture"))));
            return;
        }

        if (CamFixtures.CannotTurn(_job) is { } why)
        {
            PropsPanel.Children.Add(Note(why));
        }
        else
        {
            PropsPanel.Children.Add(Choices(
                Choice("Pela face", !_placeByTurn, () => SetPlaceMode(false), "Clique numa face da peça e diga onde ela encosta."),
                Choice("Pelo giro", _placeByTurn, () => SetPlaceMode(true), "Gire a partir da posição da fixação anterior.")));
            if (_placeByTurn)
            {
                PropsPanel.Children.Add(Choices([.. new[] { ModelTurn.XMinus90, ModelTurn.XPlus90, ModelTurn.YMinus90, ModelTurn.YPlus90, ModelTurn.ZMinus90, ModelTurn.ZPlus90, ModelTurn.Flip, ModelTurn.FlipY }
                    .Select(t => (Control)Choice(CamFixtures.TurnName(t), false, () => Turn([.. place.Turns, t])))]));
            }
            else if (_placeFace is not { } normal)
            {
                PropsPanel.Children.Add(Note(_partMesh is null ? "A peça não está no 3D: use \"Pelo giro\"."
                    : place.Confirmed ? "Para escolher outra face, clique em \"Pela face\"." : "Clique numa face da peça no 3D."));
            }
            else
            {
                PropsPanel.Children.Add(Note("Face escolhida (em laranja). Ela vai para:"));
                Control To(string text, FixtureTarget target) => Choice(text, _placeTarget == target, () =>
                {
                    IReadOnlyList<ModelTurn> turns = CamFixtures.PlaceFace(place.Turns, normal, target)!;
                    _placeTarget = target;
                    _placeFace = target switch { FixtureTarget.FixedJaw => new Point3(0, 1, 0), FixtureTarget.Support => new Point3(0, 0, -1), _ => new Point3(0, 0, 1) };
                    Turn(turns);
                });
                PropsPanel.Children.Add(Choices(To("Mordente fixo", FixtureTarget.FixedJaw), To("Apoio (calços)", FixtureTarget.Support), To("Para cima", FixtureTarget.Up)));
                if (_placeTarget is { } at)
                {
                    PropsPanel.Children.Add(Choices(
                        Choice("↺ 90°", false, () => Turn(CamFixtures.Spin(place.Turns, at, false)), "Roda sem tirar a face do lugar."),
                        Choice("↻ 90°", false, () => Turn(CamFixtures.Spin(place.Turns, at, true)), "Roda sem tirar a face do lugar.")));
                }
            }

            if (place.Turns.Count > 0)
            {
                PropsPanel.Children.Add(Choices(Choice("Voltar à posição da anterior", false, () => Turn([]))));
            }
        }

        PropsPanel.Children.Add(Note("A partir da fixação anterior: " + CamFixtures.TurnText(place.Turns) + "."));
        if (place.Confirmed)
        {
            PropsPanel.Children.Add(UiKit.StatusNote("✓ Posição confirmada.", "ok"));
        }
        else
        {
            PropsPanel.Children.Add(UiKit.StatusNote(CamFixtures.PlaceMissing + ". Sem isso, Gerar fica travado.", "pending"));
            PropsPanel.Children.Add(Choices(Choice("Confirmar posição", false, () =>
            {
                CamFixtures.Confirm(_job);
                Refresh(keep: true);
            })));
        }

        void SetPlaceMode(bool turn)
        {
            _placeByTurn = turn;
            if (!turn && place.Confirmed)
            {
                Turn(place.Turns); // quer escolher outra face: a mesma posição volta a pedir a confirmação
            }

            (_placeFace, _placeTarget) = (null, null);
            ClearFaces();
            ShowPartInScene();
            BuildProps();
        }
    }

    /// <summary>Onde ficam o mordente fixo e o apoio, no 3D, com o cartão da fixação aberto.</summary>
    private void FixtureLabels(List<(Point3 At, string Text)> labels)
    {
        if (ManyFixtures && Rows.SelectedItem?.Tag is TreeTag { Kind: "fixture" } && CamJobStock.Check(_job).Solid is { } s)
        {
            double x = (s.MinX + s.MaxX) / 2, z = (s.MinZ + s.MaxZ) / 2;
            labels.Add((new Point3(x, s.MaxY, z), "mordente fixo"));
            labels.Add((new Point3(x, (s.MinY + s.MaxY) / 2, s.MinZ), "apoio"));
        }
    }
}
