using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using System.Data;
using Microsoft.Data.SqlClient;

namespace JitDexServer.Services;

internal static class AccountEndpoints
{
    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword("", Guid.NewGuid().ToString());

    public static void MapAccounts(this WebApplication app)
    {
        app.MapPost("/auth/signup", (HttpContext ctx, IFormCollection form) =>
            Submit(ctx, form, true)).RequireRateLimiting("accounts");
        app.MapPost("/auth/login", (HttpContext ctx, IFormCollection form) =>
            Submit(ctx, form, false)).RequireRateLimiting("accounts");
        app.MapPost("/auth/logout", async (HttpContext ctx, IFormCollection form) =>
        {
            await ctx.SignOutAsync();
            return Results.LocalRedirect("/");
        });
    }

    private static async Task<IResult> Submit(HttpContext ctx, IFormCollection form, bool signup)
    {
        var page = signup ? "/signup" : "/login";
        IResult Error(string code) => Results.LocalRedirect($"{page}?error={code}");
        IResult StorageError(string reason)
        {
            ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("JitDex.Accounts")
                .LogWarning("Account database operation failed ({Reason}).", reason);
            return Error(ctx.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment() ? reason : "storage");
        }
        var email = form["email"].ToString().Trim();
        var password = form["password"].ToString();
        var name = form["displayName"].ToString().Trim();
        if (email.Length is 0 or > 254 || !new EmailAddressAttribute().IsValid(email)
            || password.Length is 0 or > 256 || (signup && (password.Length < 12 || name.Length > 60)))
            return Error("input");

        var configuration = ctx.RequestServices.GetRequiredService<IConfiguration>();
        var connectionString = configuration.GetConnectionString(ConfigurationKeys.UserDatabase)
            ?? configuration[ConfigurationKeys.UserDatabase];
        if (string.IsNullOrWhiteSpace(connectionString)) return StorageError("missing-config");

        Guid id;
        bool connected = false;
        try
        {
            await using var db = new SqlConnection(connectionString);
            await db.OpenAsync(ctx.RequestAborted);
            connected = true;
            await using var cmd = db.CreateCommand();
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = email;
            if (signup)
            {
                id = Guid.NewGuid();
                cmd.CommandText = """
                    INSERT INTO dbo.jitdex_accounts (id, email, display_name, password_hash)
                    VALUES (@id, @email, @name, @hash)
                    """;
                cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 60).Value = name;
                cmd.Parameters.Add("@hash", SqlDbType.NVarChar, 512).Value = Hasher.HashPassword(email, password);

                try
                {
                    await cmd.ExecuteNonQueryAsync(ctx.RequestAborted);
                }
                catch (SqlException ex) when (ex.Number == 208)
                {
                    using var stream = typeof(AccountEndpoints).Assembly.GetManifestResourceStream("JitDex.AccountSchema")!;
                    using var reader = new StreamReader(stream);
                    await using var setup = new SqlCommand(await reader.ReadToEndAsync(ctx.RequestAborted), db);
                    await setup.ExecuteNonQueryAsync(ctx.RequestAborted);
                    await cmd.ExecuteNonQueryAsync(ctx.RequestAborted);
                }

            }
            else
            {
                cmd.CommandText = """
                    SELECT id, email, display_name, password_hash FROM dbo.jitdex_accounts
                    WHERE email = @email
                    """;
                await using var reader = await cmd.ExecuteReaderAsync(ctx.RequestAborted);
                var found = await reader.ReadAsync(ctx.RequestAborted);
                var hash = found ? reader.GetString(3) : DummyHash;
                if (Hasher.VerifyHashedPassword(email, hash, password) == PasswordVerificationResult.Failed || !found)
                    return Error("login");
                id = reader.GetGuid(0);
                email = reader.GetString(1);
                name = reader.GetString(2);
            }
        }
        catch (SqlException ex) when (signup && ex.Number is 2601 or 2627)
        {
            return Error("signup");
        }
        catch (SqlException ex)
        {
            ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("JitDex.Accounts")
                .LogWarning("Azure SQL error {Number} during {Stage}.", ex.Number, connected ? "account query" : "connection");
            return StorageError(ex.Number switch
            {
                18456 => "db-auth",
                229 or 262 or 2760 => "db-permission",
                4060 or 916 => "db-name",
                207 or 208 => "db-schema",
                40615 or 47073 => "db-firewall",
                11001 => "db-dns",
                -2 or 258 or 10060 => connected ? "db-query-timeout" : "db-connect-timeout",
                10061 => "db-refused",
                -1 or 2 or 53 => "db-connect",
                _ => "db-server"
            });
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            return StorageError("db-format");
        }
        catch (TimeoutException)
        {
            return StorageError(connected ? "db-query-timeout" : "db-connect-timeout");
        }

        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, id.ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Name, name.Length > 0 ? name : email)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        await ctx.SignInAsync(new ClaimsPrincipal(identity));
        return Results.LocalRedirect("/account");
    }
}
