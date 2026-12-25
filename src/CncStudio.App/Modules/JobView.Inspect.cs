using CncStudio.App.Graphics;
using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-GEOM-01, Inspecionar na fresa: chave do menu do botão direito no 3D. Ligada, o clique continua escolhendo a face ou a aresta e também
/// mostra as medidas; Shift + clique mede a distância até a de antes sem mudar a escolha.
/// </summary>
public partial class JobView
{
    private bool _inspect;
    private (MeshFace? Face, MeshEdge? Edge, Point3 At)? _measured;

    private void InitInspect() => Scene3D.MenuRequested += (_, _) =>
        InspectOverlay.OpenMenu(Scene3D, _inspect, () => SetInspect(!_inspect), Scene3D.FramePart, HasSelection && _limitPick is null ? ClearPartChoice : null);

    private void SetInspect(bool on)
    {
        _inspect = on;
        Scene3D.Inspecting = on;
        ClearMeasure();
    }

    private void ClearMeasure()
    {
        _measured = null;
        Scene3D.SetInspect([], [], null);
    }

    private void ClearPartChoice()
    {
        _partSelection.Clear();
        _partEdges.Clear();
        ChoiceChanged(null, fromPart: false);
    }

    /// <summary>Mostra a medida do clique. True = foi só medida (Shift): a escolha não muda.</summary>
    private bool Measure(MeshFace? face, MeshEdge? edge, Point3 at, bool shift)
    {
        if (!_inspect || _partList is not { } list || (face is null && edge is null))
        {
            return false;
        }

        var before = shift ? _measured : null;
        InspectGap? gap = null;
        string? note = null;
        if (before is { } b && (b.Face?.Id != face?.Id || b.Edge?.Id != edge?.Id))
        {
            gap = b.Face is { } fa && face is not null ? MeshInspect.Gap(fa, b.At, face) : b.Edge is { } ea && edge is not null ? MeshInspect.Gap(ea, edge) : null;
            note = gap is not null ? null : (b.Face is null) == (face is null) ? "Não são paralelas: sem distância entre elas." : "Distância: use duas faces ou duas arestas.";
        }

        _measured = (face, edge, at);
        InspectFacts facts = face is not null ? MeshInspect.Of(list.Item(face), face) : MeshInspect.Of(list.Item(edge!), edge!);
        MeshFace?[] faces = gap is null ? [face] : [face, before?.Face];
        MeshEdge?[] edges = gap is null ? [edge] : [edge, before?.Edge];
        Scene3D.SetInspect([.. faces.OfType<MeshFace>().SelectMany(f => f.Triangles)], edges.OfType<MeshEdge>().Select(x => x.Points), facts, at, gap, note);
        return shift;
    }
}
