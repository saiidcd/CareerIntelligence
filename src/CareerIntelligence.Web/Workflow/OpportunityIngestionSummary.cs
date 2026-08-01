using CareerIntelligence.Application.Opportunities;

namespace CareerIntelligence.Web.Workflow;

public sealed class OpportunityIngestionSummary
{
    public OpportunityIngestionMethod Method { get; set; } = OpportunityIngestionMethod.PastePosting;
    public string? SubmittedUrl { get; set; }
    public string? FinalUrl { get; set; }
    public JobPageContentSource ContentSource { get; set; } = JobPageContentSource.None;
    public IReadOnlyList<JobPostingUrlIngestionWarning> Warnings { get; set; } = [];
}
