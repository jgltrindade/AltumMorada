namespace AltumMorada.Domain.Settings;

/// <summary>
/// Sequência para códigos legíveis (ex.: "property" → IM-000001). Sempre lida com SELECT … FOR UPDATE.
/// </summary>
public class CodeSequence
{
    public string Name { get; private set; } = null!;
    public long NextValue { get; private set; }

    private CodeSequence() { }

    public CodeSequence(string name, long startAt = 1)
    {
        Name = name;
        NextValue = startAt;
    }

    public long Take() => NextValue++;
}
