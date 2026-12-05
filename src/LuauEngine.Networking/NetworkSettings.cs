namespace LuauEngine.Networking;

public sealed record NetworkSettings(
    int DisconnectTimeoutMs = 5000,
    int PingIntervalMs = 1000,
    int MaxConnectAttempts = 10,
    int ReconnectDelayMs = 500,
    int IntroductionTimeoutMs = 5000,
    JoinCode? JoinCode = null,
    int? MigrationListenPort = null,
    int MigrationCandidateTimeoutMs = 3000)
{
    public int DisconnectTimeoutMs { get; init; } = RequireDisconnectTimeout(
        DisconnectTimeoutMs,
        PingIntervalMs);

    public int PingIntervalMs { get; init; } = RequirePositive(
        PingIntervalMs,
        nameof(PingIntervalMs));

    public int MaxConnectAttempts { get; init; } = RequirePositive(
        MaxConnectAttempts,
        nameof(MaxConnectAttempts));

    public int ReconnectDelayMs { get; init; } = RequirePositive(
        ReconnectDelayMs,
        nameof(ReconnectDelayMs));

    public int IntroductionTimeoutMs { get; init; } = RequirePositive(
        IntroductionTimeoutMs,
        nameof(IntroductionTimeoutMs));

    public int? MigrationListenPort { get; init; } = RequireMigrationPort(MigrationListenPort);

    public int MigrationCandidateTimeoutMs { get; init; } = RequirePositive(
        MigrationCandidateTimeoutMs,
        nameof(MigrationCandidateTimeoutMs));

    public bool IsEncrypted => JoinCode != null;

    public bool CanBecomeHost => MigrationListenPort != null;

    public void Validate()
    {
        if (DisconnectTimeoutMs <= PingIntervalMs)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DisconnectTimeoutMs),
                "Disconnect timeout must be greater than the ping interval.");
        }

        RequirePositive(IntroductionTimeoutMs, nameof(IntroductionTimeoutMs));
        RequireMigrationPort(MigrationListenPort);
        RequirePositive(MigrationCandidateTimeoutMs, nameof(MigrationCandidateTimeoutMs));
    }

    private static int RequireDisconnectTimeout(int value, int pingIntervalMs)
    {
        RequirePositive(value, nameof(DisconnectTimeoutMs));
        if (value <= pingIntervalMs)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DisconnectTimeoutMs),
                "Disconnect timeout must be greater than the ping interval.");
        }

        return value;
    }

    private static int? RequireMigrationPort(int? port)
    {
        if (port is < 1 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(MigrationListenPort));
        }

        return port;
    }

    private static int RequirePositive(int value, string propertyName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(propertyName);
        }

        return value;
    }
}
