namespace ArenaRE;

/// <summary>Temple donation and weekly blessing outcome.</summary>
/// <param name="Succeeded">Whether the donation was accepted.</param>
/// <param name="BlessingGranted">Whether <see cref="PlayerStatusState.BlessingBonus"/> increased.</param>
/// <param name="GoldDonated">Gold deducted.</param>
/// <param name="MinimumDonation">Required minimum donation in gold.</param>
/// <param name="BonusAdded">Raw 256-scale blessing bonus added.</param>
/// <param name="NewBlessingBonus">Updated total <see cref="PlayerStatusState.BlessingBonus"/>.</param>
/// <param name="Reason">Refusal or failure reason.</param>
public readonly record struct TempleBlessingResult(
    bool Succeeded,
    bool BlessingGranted,
    uint GoldDonated,
    uint MinimumDonation,
    ushort BonusAdded,
    ushort NewBlessingBonus,
    string Reason);
