namespace JitDexServer.Services;

internal static class ConfigurationKeys
{
    public const string UserDatabase = "CONNECTION_STRING";
    public const string ImageStorage = "BLOB_CONNECTION";
    public const string Gemini = "GEMINI_KEY";

    public static string? Read(IConfiguration configuration, string key) =>
        configuration[key] ?? configuration.GetConnectionString(key);
}
