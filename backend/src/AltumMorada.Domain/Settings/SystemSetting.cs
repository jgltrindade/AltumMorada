namespace AltumMorada.Domain.Settings;

/// <summary>Configuração do sistema em formato chave/valor JSON.</summary>
public class SystemSetting
{
    public string Key { get; private set; } = null!;
    public string Value { get; private set; } = null!;
    public DateTime UpdatedAt { get; private set; }
    public long? UpdatedById { get; private set; }

    private SystemSetting() { }

    public SystemSetting(string key, string jsonValue, DateTime now, long? userId)
    {
        Key = key;
        Update(jsonValue, now, userId);
    }

    public void Update(string jsonValue, DateTime now, long? userId)
    {
        Value = jsonValue;
        UpdatedAt = now;
        UpdatedById = userId;
    }
}
