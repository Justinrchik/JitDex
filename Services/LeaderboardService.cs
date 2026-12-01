using Microsoft.Data.SqlClient;

namespace JitDexServer.Services;

public sealed record LeaderboardEntry(int Rank, string Name, int Count);

public sealed class LeaderboardService(IConfiguration configuration, PhotoStore photos)
{
    public async Task<List<LeaderboardEntry>> LoadAsync(CancellationToken token)
    {
        var accounts = new List<(Guid Id, string Name)>();
        await using (var db = new SqlConnection(ConfigurationKeys.Read(configuration, ConfigurationKeys.UserDatabase)))
        {
            await db.OpenAsync(token);
            using var command = db.CreateCommand();
            // The accounts table is created on the first signup.
            command.CommandText = """
                IF OBJECT_ID(N'dbo.jitdex_accounts', N'U') IS NULL
                    SELECT CAST(NULL AS uniqueidentifier), CAST(NULL AS nvarchar(60)) WHERE 1 = 0;
                ELSE
                    SELECT id, display_name FROM dbo.jitdex_accounts ORDER BY id;
                """;
            using var reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
            {
                var id = reader.GetGuid(0);
                var name = reader.GetString(1).Trim();
                accounts.Add((id, name.Length > 0 ? name : $"Explorer {id.ToString("N")[..6]}"));
            }
        }

        var scores = new List<(string Name, int Count)>();
        foreach (var batch in accounts.Chunk(8))
        {
            var counts = await Task.WhenAll(batch.Select(async account =>
                (account.Name, Count: await photos.CountAsync(account.Id, token))));
            scores.AddRange(counts.Where(score => score.Count > 0));
        }

        var entries = new List<LeaderboardEntry>();
        foreach (var group in scores.GroupBy(score => score.Count).OrderByDescending(group => group.Key))
        {
            var rank = entries.Count + 1;
            foreach (var score in group.OrderBy(score => score.Name, StringComparer.OrdinalIgnoreCase))
                entries.Add(new(rank, score.Name, score.Count));
        }
        return entries;
    }
}
