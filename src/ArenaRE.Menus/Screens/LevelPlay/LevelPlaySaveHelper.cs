namespace ArenaRE;

/// <summary>Captures the active gameplay snapshot and persists a classic DOS save slot.</summary>
[Level]
public class LevelPlaySaveHelper(
    AppSaveCatalog saveCatalog,
    WorldSaveWriter saveWriter,
    LevelSaveCollector collector,
    LevelPlayRenderHub render,
    LevelPlaySimulationHub sim)
{
    /// <summary>Builds and writes a save slot snapshot from the captured framebuffer pixels and palette.</summary>
    public bool WriteSlotFromSnapshot(int slotIdx, string label, byte[] shotPixels, byte[] shotPal)
    {
        var lightEngine = render.LightEngine;
        var packedLights = lightEngine.CopyLevelLightsPacked();
        collector.CaptureSaveInputs(
            packedLights,
            lightEngine.PlayerLightRadius,
            lightEngine.LightReach,
            out var levelInput,
            out var extras);
        var snap = saveWriter.BuildSave(slotIdx, label, shotPixels, shotPal, levelInput, extras);
        saveCatalog.WriteSlot(slotIdx, label, snap);
        sim.Motor.Physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, false);
        return true;
    }
}
