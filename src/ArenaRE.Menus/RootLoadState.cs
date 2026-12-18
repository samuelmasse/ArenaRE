namespace ArenaRE;

/// <summary>Bootstraps the ArenaRE application scope from the engine root scope.</summary>
[Root]
public class RootLoadState(RootScope root, InjectorScopeGraph scopes) : State
{
    /// <inheritdoc />
    public override void Load()
    {
        var app = scopes.Scope<AppScope>(root, "ArenaRE app");
        app.Get<AppStart>().Run();
    }
}
