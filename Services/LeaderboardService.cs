using Microsoft.Data.SqlClient;

namespace JitDexServer.Services;

public sealed record LeaderboardEntry(Guid Id, int Rank, string Name, int Count);

public sealed class LeaderboardService(IConfiguration configuration, PhotoStore photos)
{
    public async Task<List<LeaderboardEntry>> LoadAsync(CancellationToken token)
    {
        List<(Guid Id, string Name)> accounts;
        try { accounts = await ReadAccountsAsync(token); }
        catch (SqlException ex) when (ex.IsTransient || ex.Number is -2 or 40613 or 40197)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), token);
            accounts = await ReadAccountsAsync(token);
        }
        var scores = new List<(Guid Id, string Name, int Count)>();
        foreach (var batch in accounts.Chunk(8))
        {
            var counts = await Task.WhenAll(batch.Select(async account =>
                (account.Id, account.Name, Count: await photos.CountAsync(account.Id, token))));
            scores.AddRange(counts.Where(score => score.Count > 0));
        }

        var entries = new List<LeaderboardEntry>();
        foreach (var group in scores.GroupBy(score => score.Count).OrderByDescending(group => group.Key))
        {
            var rank = entries.Count + 1;
            foreach (var score in group.OrderBy(score => score.Name, StringComparer.OrdinalIgnoreCase))
                entries.Add(new(score.Id, rank, score.Name, score.Count));
        }
        return entries;
    }

    public async Task<(string Name, List<Sighting> Jits)?> GetProfileAsync(Guid id, CancellationToken token)
    {
        var accounts = await ReadAccountsAsync(token, id);
        if (accounts.Count == 0) return null;
        return (accounts[0].Name, await photos.ListAsync(id, token));
    }

    private async Task<List<(Guid Id, string Name)>> ReadAccountsAsync(CancellationToken token, Guid? profileId = null)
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
                    SELECT id, display_name FROM dbo.jitdex_accounts WHERE @id IS NULL OR id = @id ORDER BY id;
                """;
            command.Parameters.Add("@id", System.Data.SqlDbType.UniqueIdentifier).Value = (object?)profileId ?? DBNull.Value;
            using var reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
            {
                var id = reader.GetGuid(0);
                var name = reader.IsDBNull(1) ? "" : reader.GetString(1).Trim();
                accounts.Add((id, name.Length > 0 ? name : $"Explorer {id.ToString("N")[..6]}"));
            }
        }

        return accounts;
    }
}
