namespace CncStudio.App.Modules;

/// <summary>Cores do tema CMYK (escuro): mesma paleta da versão web. "Normal" = azul-escuro do DESK-TEMA-01 (igual ao App.axaml).</summary>
public static class CmykPalette
{
    public static readonly (string Key, string Normal, string Cmyk)[] DarkKeys =
    [
        ("RibbonBackground", "#161B22", "#10303B"),
        ("PanelBackground", "#0D1117", "#0B1418"),
        ("CardBackground", "#1C2330", "#13242B"),
        ("StatusBackground", "#11161D", "#081013"),
        ("SubtleBorder", "#30363D", "#24414C"),
        ("TabHoverBackground", "#1C2330", "#17323C"),
        ("TabActiveBackground", "#1A3358", "#0B4660"),
        ("RibbonIcon", "#9CC3E6", "#00AEEF"),
    ];
}
