namespace AltumMorada.IntegrationTests.Infrastructure;

/// <summary>
/// Testes que avançam o relógio compartilhado (FakeTimeProvider) rodam isolados, sem paralelismo,
/// para não interferir em janelas de tempo de outros testes.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ClockCollection
{
    public const string Name = "Relógio controlado";
}
