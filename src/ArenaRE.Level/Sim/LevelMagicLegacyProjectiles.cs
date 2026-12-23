namespace ArenaRE;

/// <summary>Steps legacy external projectiles without <see cref="ProjectileFlight"/> and clears projectiles on floor change.</summary>
[Level]
public class LevelMagicLegacyProjectiles(
    WorldSession session,
    LevelPlayerMotor motor,
    LevelEntArena arena,
    LevelProjectileBag projectiles,
    LevelCombatSystem combat,
    LevelSoundQueue sounds,
    LevelMagicProjectileHits hits,
    LevelMagicSpellDispatcher dispatcher)
{
    /// <summary>Collects any managed projectiles that have not yet been assigned a managed slot.</summary>
    public List<EntMutIdx>? CollectUnassignedManaged()
    {
        var list = projectiles.Ents;
        List<EntMutIdx>? unassigned = null;

        for (var i = 0; i < list.Length; i++)
        {
            var proj = list[i];

            if (proj.IsAlive && proj.HasProjectileFlight && !proj.HasProjectileSlot)
            {
                unassigned ??= [];
                unassigned.Add(proj);
            }
        }

        return unassigned;
    }

    /// <summary>Advances all external projectiles lacking a <see cref="ProjectileFlight"/> component.</summary>
    public void StepAll()
    {
        var list = projectiles.Ents;
        List<EntMutIdx>? external = null;

        for (var i = list.Length - 1; i >= 0; i--)
        {
            var proj = list[i];

            if (!proj.HasProjectileFlight)
            {
                external ??= [];
                external.Add(proj);
            }
        }

        if (external == null)
            return;

        for (var i = 0; i < external.Count; i++)
            StepSingle(external[i]);
    }

    /// <summary>Disposes all projectile Ents in the level on in-place floor change.</summary>
    public void DisposeAllProjectiles()
    {
        var projEnts = projectiles.Ents;

        if (projEnts.Length == 0)
            return;

        var toDispose = new List<EntMutIdx>(projEnts.Length);

        for (var i = 0; i < projEnts.Length; i++)
            toDispose.Add(projEnts[i]);

        for (var i = 0; i < toDispose.Count; i++)
            arena.TryDispose(toDispose[i]);
    }

    private void StepSingle(EntMutIdx proj)
    {
        proj.AnimTimer--;
        var nextPos = new Vec3i(proj.Position.X + proj.Velocity.X, proj.Position.Y + proj.Velocity.Y, proj.Position.Z);
        proj.Position = nextPos;
        var hitWall = hits.CheckWallHit(nextPos.X, nextPos.Y, nextPos.Z).Hit;

        if (proj.AnimTimer <= 0 || hitWall)
        {
            if (hitWall && proj.SpellId >= 0)
                sounds.EnqueueSpatial("EXPLODE.VOC", nextPos, 0.80f);

            arena.TryDispose(proj);
            return;
        }

        if ((proj.Flags & LevelEntFlags.Hostile) != 0)
        {
            if (LevelMagicRules.ApproxDist(nextPos, motor.Position) < 56)
            {
                sounds.Enqueue("EXPLODE.VOC", 0.90f);
                var spell = session.State.Archive.TryGetSpell(proj.SpellId);

                if (spell != null)
                    dispatcher.ApplySpellEffects(MagicSpellTarget.Player, spell.Value, 5);

                arena.TryDispose(proj);
            }

            return;
        }

        var hitActor = hits.FindExternalHitActor(nextPos);

        if (hitActor == null)
            return;

        if (proj.SpellId < 0)
            combat.ResolvePlayerHitActor(hitActor.Value, true);
        else
        {
            var spell = session.State.Archive.TryGetSpell(proj.SpellId);

            if (spell != null)
                dispatcher.ApplySpellEffects(
                    MagicSpellTarget.ForActor(hitActor.Value), spell.Value, session.Player.Identity.Level + 1);
        }

        arena.TryDispose(proj);
    }
}
