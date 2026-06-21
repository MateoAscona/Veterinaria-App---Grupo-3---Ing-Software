namespace VeterinaryApp.Infrastructure.Persistence;

public sealed class SeedRun
{
    public int Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public DateTime CompletedAtUtc { get; set; }
}
