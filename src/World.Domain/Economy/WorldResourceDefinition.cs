namespace StrikeSector.World.Domain.Economy;

public sealed class WorldResourceDefinition
{
    public const int MaxNameLength = 32;
    public const int MaxIconPathLength = 256;

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string IconPath { get; set; } = string.Empty;
    public int InitialAmount { get; set; }
    public int SortOrder { get; set; }

    /// <summary>World Builder hotkey, 1–9. Null means this resource cannot be painted.</summary>
    public int? PaintDigit { get; set; }

    /// <summary>Global interval for this resource across all cities. 0 pauses production.</summary>
    public int ProductionIntervalSeconds { get; set; }

    /// <summary>Starting city production; existing city amounts and upgrades are independent.</summary>
    public int ProductionAmountPerTick { get; set; } = 1;

    /// <summary>Inclusive range used when the admin randomizes bot-city production.</summary>
    public int ProductionMinimumAmountPerTick { get; set; } = 1;
    public int ProductionMaximumAmountPerTick { get; set; } = 1;

    /// <summary>Last grant time. Null means the clock has not been armed yet.</summary>
    public DateTimeOffset? LastProductionAt { get; set; }

    public static bool TryNormalizeName(string? name, out string display, out string? error)
    {
        display = (name ?? string.Empty).Trim();
        if (display.Length == 0)
        {
            error = "Name is required.";
            return false;
        }

        if (display.Length > MaxNameLength)
        {
            error = $"Name cannot exceed {MaxNameLength} characters.";
            return false;
        }

        error = null;
        return true;
    }
}
