using ArabicKnowledgeSearch.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace ArabicKnowledgeSearch.Services;

public interface ISqlArticleRepository
{
    Task<int> GetCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Article>> GetPageAsync(int skip, int take, CancellationToken ct = default);
    Task<Article?> GetByIdAsync(int id, CancellationToken ct = default);
}

public class SqlArticleRepository : ISqlArticleRepository
{
    private readonly string _connectionString;

    public SqlArticleRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException("لم يتم العثور على connection string باسم 'SqlServer' في appsettings.json");
    }

    public async Task<int> GetCountAsync(CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(_connectionString);
        var command = new CommandDefinition("SELECT COUNT(*) FROM dbo.Articles", cancellationToken: ct);
        return await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task<IReadOnlyList<Article>> GetPageAsync(int skip, int take, CancellationToken ct = default)
    {
        const string sql = @"
            SELECT [Id], [SourceId], [Title], [Content], [Url], [Hash], [Metadata]
            FROM dbo.Articles
            ORDER BY [Id]
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";

        await using var connection = new SqlConnection(_connectionString);
        var command = new CommandDefinition(sql, new { Skip = skip, Take = take }, cancellationToken: ct);
        var rows = await connection.QueryAsync<Article>(command);
        return rows.AsList();
    }

    public async Task<Article?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        const string sql = @"
            SELECT [Id], [SourceId], [Title], [Content], [Url], [Hash], [Metadata]
            FROM dbo.Articles WHERE [Id] = @Id";

        await using var connection = new SqlConnection(_connectionString);
        var command = new CommandDefinition(sql, new { Id = id }, cancellationToken: ct);
        return await connection.QuerySingleOrDefaultAsync<Article>(command);
    }
}
