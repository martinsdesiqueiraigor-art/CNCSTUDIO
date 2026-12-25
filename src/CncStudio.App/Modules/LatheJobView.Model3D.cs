using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Step;

namespace CncStudio.App.Modules;

/// <summary>
/// TORNO-3D-01: perfil do torno a partir da peça em STEP ou STL. Lê a malha, tira a meia seção (<see cref="LatheRevolution"/>) e põe
/// fora, furo e face no trabalho, como o DXF. Eixo e "virar" relêem o mesmo arquivo (guardado só na memória desta sessão).
/// </summary>
public partial class LatheJobView
{
    private TriangleMesh? _modelMesh;
    private bool _modelLoading;

    /// <summary>Seletor de arquivo STL ou STEP (o mesmo do CAM 3D).</summary>
    public Func<Task<(string Name, byte[] Data)?>>? PickModel { get; set; }

    private void WireModel()
    {
        OpenModelButton.Click += async (_, _) => await OpenModel();
        ModelAxis.SelectionChanged += (_, _) => ReapplyModel();
        ModelFlip.IsCheckedChanged += (_, _) => ReapplyModel();
    }

    private async Task OpenModel()
    {
        if (PickModel is not null && await PickModel() is { } file)
        {
            await OpenModelFile(file.Name, file.Data);
        }
    }

    private async Task OpenModelFile(string fileName, byte[] data)
    {
        bool isStep = fileName.EndsWith(".step", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".stp", StringComparison.OrdinalIgnoreCase);
        Errors.Text = isStep ? "Lendo o STEP…" : "Lendo o STL…";
        TriangleMesh? mesh;
        if (isStep)
        {
            StepResult step = await Task.Run(() => StepMeshReader.Read(data));
            mesh = step.Mesh;
            if (mesh is null)
            {
                Errors.Text = "• " + step.Error;
                return;
            }
        }
        else
        {
            StlResult stl = await Task.Run(() => StlReader.Read(data));
            mesh = stl.Mesh;
            if (mesh is null)
            {
                Errors.Text = "• " + stl.Error;
                return;
            }
        }

        // arquivo novo: eixo automático e sem virar
        _modelLoading = true;
        ModelAxis.SelectedIndex = 0;
        ModelFlip.IsChecked = false;
        _modelLoading = false;
        _modelMesh = mesh;
        ApplyModel(fileName, rename: true);
    }

    /// <summary>Eixo ou "virar" mudou: relê o mesmo arquivo; trabalho aberto do disco sem o arquivo na memória pede para abrir de novo.</summary>
    private void ReapplyModel()
    {
        if (_modelLoading || _job.Model is not { } m)
        {
            return;
        }

        if (_modelMesh is null)
        {
            Errors.Text = $"• Para trocar o eixo ou virar, abra de novo o {m.FileName} (Abrir peça).";
            return;
        }

        ApplyModel(m.FileName, rename: false);
    }

    private const string DefaultName = "TORNO";

    /// <summary>Nome que veio do arquivo da peça; null = digitado ou lido do trabalho salvo.</summary>
    private string? _nameFromPart;

    /// <summary>A peça dá o nome só ao trabalho que ainda não tem um: nome digitado ou de trabalho salvo fica como está.</summary>
    private void NameFromPart(string fileName)
    {
        if (_job.Name == DefaultName || _job.Name == _nameFromPart)
        {
            _job.Name = _nameFromPart = Path.GetFileNameWithoutExtension(fileName).ToUpperInvariant();
        }
    }

    private void ApplyModel(string fileName, bool rename)
    {
        RevolutionAxis? axis = ModelAxis.SelectedIndex switch { 1 => RevolutionAxis.X, 2 => RevolutionAxis.Y, 3 => RevolutionAxis.Z, _ => null };
        LatheRevolutionResult r = LatheRevolution.FromMesh(_modelMesh!, axis, ModelFlip.IsChecked == true);
        if (!r.Ok)
        {
            Errors.Text = "• " + r.Error;
            return;
        }

        if (rename)
        {
            NameFromPart(fileName);
        }

        _job.Profile = r.Contours!.Outside;
        _job.Bore = r.Contours.Bore;
        _job.FaceProfile = r.Contours.Face;
        _placedMesh = r.Placed;
        _job.Model = new LatheModelSource(Path.GetFileName(fileName), r.Axis, ModelFlip.IsChecked == true);
        ModelRow.IsVisible = true;
        Refresh(keep: true);
        if (r.Contours.Warnings.Count > 0)
        {
            Errors.Text = string.Join("\n", r.Contours.Warnings.Select(w => "• " + w));
        }
    }

    /// <summary>Perfil novo por DXF ou pontos: o modelo 3D deixa de ser a origem.</summary>
    private void ForgetModel()
    {
        _job.Model = null;
        _modelMesh = _placedMesh = null;
        ModelRow.IsVisible = false;
    }

    /// <summary>Trabalho aberto: mostra eixo e virada guardados (o arquivo 3D não vem junto).</summary>
    private void LoadModel(LatheModelSource? model)
    {
        _job.Model = model;
        _modelMesh = _placedMesh = null;
        _modelLoading = true;
        ModelAxis.SelectedIndex = model is null ? 0 : (int)model.Axis + 1;
        ModelFlip.IsChecked = model?.Flipped == true;
        _modelLoading = false;
        ModelRow.IsVisible = model is not null;
    }

    private string ModelTitle()
    {
        if (_job.Model is not { } m)
        {
            return "";
        }

        string flip = m.Flipped ? ", virada" : "";
        return $"\nDo modelo 3D {m.FileName} (eixo {m.Axis}{flip}).";
    }
}
