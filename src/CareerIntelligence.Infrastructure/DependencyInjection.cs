using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CareerIntelligence.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("CareerIntelligence") ?? "Data Source=career-intelligence.db";

        services.AddDbContext<CareerIntelligenceDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<ISystemClock, SystemClock>();
        services.AddScoped<IOpportunityStore, OpportunityStore>();
        services.AddScoped<ICareerProfileStore, CareerProfileStore>();
        services.AddScoped<DatabaseInitializer>();
        services.AddScoped<ISubmitOpportunityService, SubmitOpportunityService>();
        services.AddScoped<IEditOpportunityService, EditOpportunityService>();
        services.AddScoped<IReevaluateOpportunityService, ReevaluateOpportunityService>();
        services.AddScoped<IOpportunityQueryService, OpportunityQueryService>();
        services.AddScoped<IExtractJobPostingService, ExtractJobPostingService>();
        services.AddScoped<IChangeOpportunityStatusService, ChangeOpportunityStatusService>();
        services.AddScoped<IOpportunityEvaluator, DeterministicOpportunityEvaluator>();
        services.AddSingleton<IDeterministicJobPostingExtractionProvider, DeterministicJobPostingExtractor>();
        services.AddScoped<IJobPostingExtractionProvider, CompositeJobPostingExtractionProvider>();
        services.AddScoped<LlmJobPostingExtractionPromptFactory>();

        return services;
    }
}
