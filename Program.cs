using System.Net.Http.Headers;
using ArabicKnowledgeSearch.Options;
using ArabicKnowledgeSearch.Services;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<OpenSearchOptions>(builder.Configuration.GetSection("OpenSearch"));
builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection("Ollama"));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Arabic Knowledge Search API",
        Version = "v1",
        Description = "مشروع تجريبي لاختبار قدرات وحدود OpenSearch على بيانات عربية: " +
                      "بحث نصي (BM25)، بحث دلالي (kNN عبر bge-m3/Ollama)، بحث هجين (Hybrid)، " +
                      "بحث ضبابي (Fuzzy)، إكمال تلقائي، ومقالات مشابهة (More Like This)."
    });
});

// عميل Ollama لتوليد الـ embeddings
builder.Services.AddHttpClient<IEmbeddingService, OllamaEmbeddingService>((sp, client) =>
{
    var opts = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
    client.BaseAddress = new Uri(opts.Uri);
    client.Timeout = TimeSpan.FromMinutes(5);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
});

// عميل OpenSearch الخام (REST)
builder.Services.AddHttpClient<OpenSearchRestClient>((sp, client) =>
{
    var opts = sp.GetRequiredService<IOptions<OpenSearchOptions>>().Value;
    client.BaseAddress = new Uri(opts.Uri);
    client.Timeout = TimeSpan.FromMinutes(5);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
});

builder.Services.AddScoped<ISqlArticleRepository, SqlArticleRepository>();
builder.Services.AddScoped<IOpenSearchIndexService, OpenSearchIndexService>();
builder.Services.AddScoped<IOpenSearchSearchService, OpenSearchSearchService>();

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Arabic Knowledge Search API v1");
    c.RoutePrefix = "swagger";
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors();
app.MapControllers();

app.Run();
