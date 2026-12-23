namespace CncStudio.Core.Scene;

/// <summary>Papel de cada parte da cena: decide a cor e o que a tela pode esconder ou destacar.</summary>
public enum SceneRole
{
    /// <summary>Material da peça (bruto e superfícies usinadas).</summary>
    Material,

    /// <summary>Face de corte da vista em seção (torno com 1/4 removido).</summary>
    Section,

    /// <summary>Fixação: morsa, grampo, placa (base).</summary>
    Fixture,

    /// <summary>Mordentes e castanhas, que encostam na peça.</summary>
    FixtureJaw,

    /// <summary>Parte cortante da ferramenta (ou o inserto, no torno).</summary>
    Tool,

    /// <summary>Porta-ferramenta (ou o suporte do inserto).</summary>
    Holder,

    /// <summary>Trajetória em avanço de trabalho.</summary>
    FeedPath,

    /// <summary>Trajetória em avanço rápido (G00).</summary>
    RapidPath,

    /// <summary>G00 que encostou no material: destacado em vermelho.</summary>
    RapidInMaterial,

    /// <summary>Só o movimento que está sendo executado agora (a trajetória inteira fica escondida por padrão).</summary>
    CurrentPath,

    /// <summary>Contorno da peça desenhado como aramado (Trabalho fresa: os contornos 2D em Z 0).</summary>
    PartOutline,

    /// <summary>Seta de eixo do zero (X vermelho, Y verde, Z azul); a cor vem na própria linha.</summary>
    Axis,

    /// <summary>Arestas da peça escolhidas para uma operação (Trabalho fresa com peça STEP): linha laranja por cima de tudo.</summary>
    Highlight,

    /// <summary>Peça pronta (STEP) no Trabalho fresa: sólida, transparente sobre o material ou quase invisível (aramado). Opacidade em <see cref="SceneSnapshot.PartOpacity"/>.</summary>
    Part,

    /// <summary>Entrada da ferramenta no material (rampa, hélice ou mergulho em avanço), separada do corte na vista 3D do Trabalho.</summary>
    EntryPath,

    /// <summary>Faces da operação escolhida ou da seleção: opacas e desenhadas depois dos transparentes, para o véu do bruto e da peça não apagar a cor.</summary>
    PaintedFace,

    /// <summary>Volume que a operação escolhida tirou: translúcido, desenhado depois dos transparentes.</summary>
    RemovedVolume,
}
