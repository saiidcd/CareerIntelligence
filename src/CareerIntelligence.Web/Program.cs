using System.IO;
using Microsoft.Extensions.AI;
using OpenAI;
using Microsoft.AspNetCore.DataProtection;
using CareerIntelligence.Infrastructure;
using CareerIntelligence.Infrastructure.Persistence;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Web.Components;
using CareerIntelligence.Web.Workflow;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var dataProtectionPath = Path.Combine(builder.Environment.ContentRootPath, ".keys");
Directory.CreateDirectory(dataProtectionPath);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<OpportunityExtractionDraftState>();
builder.Services.AddExceptionHandler(options => { });
builder.Services.AddProblemDetails();
builder.Services.Configure<AiExtractionOptions>(builder.Configuration.GetSection(AiExtractionOptions.SectionName));
builder.Services.AddSingleton(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiExtractionOptions>>().Value);

RegisterAiExtraction(builder);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await using (var scope = app.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
}

var configuredAiOptions = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiExtractionOptions>>().Value;
if (configuredAiOptions.Enabled && app.Services.GetService<IAiJobPostingExtractionProvider>() is null)
{
    app.Logger.LogWarning(
        "AI extraction is enabled but the configured provider is unavailable or incomplete. Deterministic extraction will remain active.");
}

app.Run();

static void RegisterAiExtraction(WebApplicationBuilder builder)
{
    var options = builder.Configuration.GetSection(AiExtractionOptions.SectionName).Get<AiExtractionOptions>() ?? new AiExtractionOptions();
    if (!options.Enabled)
    {
        return;
    }

    if (!string.Equals(options.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase))
    {
        return;
    }

    var apiKey = builder.Configuration["OpenAI:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
    if (string.IsNullOrWhiteSpace(options.Model) || string.IsNullOrWhiteSpace(apiKey))
    {
        return;
    }

    builder.Services.AddSingleton<IChatClient>(_ =>
    {
        var client = new OpenAIClient(apiKey);
#pragma warning disable OPENAI001
        return client.GetResponsesClient().AsIChatClient(options.Model);
#pragma warning restore OPENAI001
    });
    builder.Services.AddScoped<IAiJobPostingExtractionProvider, LlmJobPostingExtractionProvider>();
}
