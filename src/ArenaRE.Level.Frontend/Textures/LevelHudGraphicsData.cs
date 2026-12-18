namespace ArenaRE;

/// <summary>Cached core light tables, HUD bar panels, compass art, and boat prow images.</summary>
public struct LevelHudGraphicsData
{
    public LightTable? NormalLight;
    public LightTable? FogLight;
    public ImgGraphic? HudPanel;
    public ImgGraphic? NoSpellPatch;
    public ImgGraphic? CompassSlider;
    public ImgGraphic? CompassFrame;
    public ImgGraphic? BoatProw;
}
