using System.IO;
using Microsoft.AspNetCore.DataProtection;
using CareerIntelligence.Infrastructure;
using CareerIntelligence.Infrastructure.AI;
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
builder.Services.AddCareerIntelligenceAi(builder.Configuration);
builder.Services.AddScoped<OpportunityExtractionDraftState>();
builder.Services.AddExceptionHandler(options => { });
builder.Services.AddProblemDetails();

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

var aiConfiguration = app.Services.GetRequiredService<IAiExtractionConfiguration>();
var aiAssessment = AiExtractionConfigurationRules.Assess(aiConfiguration.GetCurrent(), aiConfiguration.IsApiKeyConfigured());
if (aiAssessment.Status == AiProviderStatus.Misconfigured)
{
    app.Logger.LogWarning(
        "AI extraction is enabled but misconfigured. Status message: {StatusMessage}",
        aiAssessment.Message);
}

app.Run();
