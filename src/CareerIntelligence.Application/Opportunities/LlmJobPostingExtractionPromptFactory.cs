namespace CareerIntelligence.Application.Opportunities;

public sealed class LlmJobPostingExtractionPromptFactory
{
    public string BuildSystemPrompt()
        => """
           Extract only facts present in the posting.
           Do not use outside knowledge.
           Do not infer currency from $ alone.
           Do not convert currencies.
           Do not infer remote eligibility from generic remote-collaboration language.
           Return null for uncertain fields.
           Evidence must be copied from the posting.
           Do not return prose outside the JSON structure.
           Do not alter the raw posting.
           Only return requested fields.
           """;

    public string BuildDeveloperPrompt(IReadOnlySet<JobPostingField> requestedFields)
    {
        var fieldList = string.Join(", ", requestedFields.OrderBy(x => (int)x).Select(DescribeField));

        return $"""
                Return structured JSON for only these requested fields: {fieldList}.
                If a requested field is not supported by the posting, return null for that field and set confidence to None.
                Compensation is a single unit covering compensation text, minimum base salary, maximum base salary, currency, confidence, and evidence.
                Use confidence labels None, Low, Medium, or High.
                Work arrangement must be one of Unknown, Remote, Hybrid, or OnSite.
                Evidence excerpts must be short and copied from the posting.
                """;
    }

    private static string DescribeField(JobPostingField field)
        => field switch
        {
            JobPostingField.CompanyName => "companyName",
            JobPostingField.Title => "title",
            JobPostingField.Location => "location",
            JobPostingField.WorkArrangement => "workArrangement",
            JobPostingField.RemotePolicyText => "remotePolicyText",
            JobPostingField.Compensation => "compensation",
            JobPostingField.Responsibilities => "responsibilities",
            JobPostingField.RequiredQualifications => "requiredQualifications",
            JobPostingField.PreferredQualifications => "preferredQualifications",
            _ => field.ToString()
        };
}
