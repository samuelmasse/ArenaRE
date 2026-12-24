namespace ArenaRE;

/// <summary>Handles resting in a rented or sneaked tavern room, including encounters and dream visions.</summary>
[Level]
public class LevelShopTavernRestController(
    WorldSession session,
    LevelAiSystem ai,
    LevelClockAndRestSystem clockAndRest,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions)
{
    /// <summary>Steps hourly tavern-room rest until recovered, expired, interrupted, or triggered by a dream vision.</summary>
    public void RestInRentedTavernRoom()
    {
        var legality = clockAndRest.EvaluateRestLegality();

        if (!legality.CanRest || !legality.IsTavernRoom)
        {
            runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(legality.BlockReason)
                ? "You do not have an active rented room here."
                : legality.BlockReason;
            return;
        }

        var maxHours = Math.Clamp(clockAndRest.ComputeHoursToFullRecovery(true, legality.RoomTier), 1, 24);
        var rested = 0;

        for (var h = 0; h < maxHours; h++)
        {
            var res = clockAndRest.StepRestHour(true, legality.RoomTier, false);

            if (res.InterruptedByEncounter)
            {
                if (res.Encounter is { } enc)
                    ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);

                runtime.Data.Nav.StatusMessage = string.IsNullOrWhiteSpace(res.Message)
                    ? "Your rest is interrupted by an attack!"
                    : res.Message;
                transitions.ExitShopToLevel();
                return;
            }

            rested += res.HoursRested;

            if (res.RoomExpired || res.IsFullyRecovered)
                break;
        }

        var dream = clockAndRest.EvaluateAndArmRiaDream();

        if (dream.Triggered)
        {
            clockAndRest.PlaceDreamSpawn();
            transitions.FadeOutToVision(VisionRequest.FromRestDream(new(rested, 0, RestOutcomeFlags.None, null, dream, null)));
            return;
        }

        var v = session.Player.Vitals;
        runtime.Data.Nav.StatusMessage =
            $"You slept for {rested} hour(s) in your room and wake refreshed (HP {v.Hp}/{v.MaxHp}, SP {v.Sp}/{v.MaxSp}).";
    }
}
