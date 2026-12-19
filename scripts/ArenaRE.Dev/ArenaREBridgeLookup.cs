namespace ArenaRE;

/// <summary>Scope lookup and JSON argument parsing helpers shared by ArenaRE AlvorBridge providers.</summary>
public class ArenaREBridgeLookup(InjectorScopeGraph graph)
{
    /// <summary>Finds the most recently created active scope matching <typeparamref name="TScope"/>.</summary>
    public TScope? FindActiveScope<TScope>() where TScope : InjectorScope
    {
        var snap = graph.Snapshot(false);

        for (var i = snap.Nodes.Length - 1; i >= 0; i--)
        {
            if (graph.TryGetActiveScope(snap.Nodes[i].Id, out var scope) && scope is TScope match)
                return match;
        }

        return null;
    }

    /// <summary>Finds a live service instance of type <typeparamref name="T"/> inside <paramref name="scope"/>.</summary>
    public T? FindService<T>(InjectorScope scope) where T : class =>
        FindService<T>(scope.SnapshotInstances());

    /// <summary>Finds a live service instance of type <typeparamref name="T"/> inside <paramref name="instances"/>.</summary>
    public T? FindService<T>(ReadOnlySpan<InjectorScopeInstance> instances) where T : class
    {
        for (var i = 0; i < instances.Length; i++)
        {
            if (instances[i].Instance is T match)
                return match;
        }

        return null;
    }

    /// <summary>Finds a boxed value-type instance of <typeparamref name="T"/> registered inside <paramref name="instances"/>.</summary>
    public bool TryFindValue<T>(ReadOnlySpan<InjectorScopeInstance> instances, out T value) where T : struct
    {
        for (var i = 0; i < instances.Length; i++)
        {
            if (instances[i].Instance is T match)
            {
                value = match;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>Finds a live service of type <typeparamref name="T"/> inside the active <typeparamref name="TScope"/>.</summary>
    public T? FindActiveService<TScope, T>() where TScope : InjectorScope where T : class
    {
        var scope = FindActiveScope<TScope>();
        return scope != null ? FindService<T>(scope) : null;
    }

    /// <summary>Reads an optional string property from <paramref name="args"/>.</summary>
    public string? GetString(JsonElement args, string propertyName)
    {
        if (args.ValueKind != JsonValueKind.Object)
            return null;

        if (!args.TryGetProperty(propertyName, out var prop))
            return null;

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
    }

    /// <summary>Attempts to parse an integer property from <paramref name="args"/>.</summary>
    public bool TryGetInt(JsonElement args, string propertyName, out int value)
    {
        value = 0;

        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(propertyName, out var prop))
            return false;

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out value))
            return true;

        return prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out value);
    }

    /// <summary>Attempts to parse a boolean property from <paramref name="args"/>.</summary>
    public bool TryGetBool(JsonElement args, string propertyName, out bool value)
    {
        value = false;

        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(propertyName, out var prop))
            return false;

        if (prop.ValueKind == JsonValueKind.True)
        {
            value = true;
            return true;
        }

        if (prop.ValueKind == JsonValueKind.False)
            return true;

        return prop.ValueKind == JsonValueKind.String && bool.TryParse(prop.GetString(), out value);
    }
}
