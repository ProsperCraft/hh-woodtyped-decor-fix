namespace ProsperCraft.HHWoodtypedDecorFix;

/// <summary>Decides what a wood-typed decor block should hold. Pure, so it can be tested without a game.</summary>
public static class FixRules
{
    /// <summary>
    /// Returns the type and material the block should have, or null when it is already valid and must be left alone.
    /// A missing or unknown type becomes the block's first type; a missing or unknown material becomes the preferred
    /// wood when the block offers it, otherwise the block's first material. Valid values are never changed.
    /// </summary>
    public static (string Type,string Material)? Repair(string? type,string? material,IReadOnlyList<string> types,IReadOnlyList<string> materials,string preferred)
    {
        if(types.Count==0 || materials.Count==0) return null;
        bool typeOk=!string.IsNullOrEmpty(type) && types.Contains(type);
        bool materialOk=!string.IsNullOrEmpty(material) && materials.Contains(material);
        if(typeOk && materialOk) return null;
        string fixedType=typeOk ? type! : types[0];
        string fixedMaterial=materialOk ? material! : materials.Contains(preferred) ? preferred : materials[0];
        return (fixedType,fixedMaterial);
    }
}

public sealed class FixConfig
{
    /// <summary>Wood used when a block has none. Must be one of the block's materials (vanilla: any wood, aged, veryaged).</summary>
    public string DefaultMaterial { get; set; } = "oak";
    /// <summary>How many individual repairs to log with their position before only counting.</summary>
    public int LogFirstRepairs { get; set; } = 25;
}
