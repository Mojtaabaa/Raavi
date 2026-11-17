using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

public enum AiPromptInputScope
{
    Selection = 1,
    Page = 2,
    Both = 3,
}

public enum AiPromptOutputType
{
    Analysis = 1,
    TextGeneration = 2,
    ContentGeneration = 3,
}

public enum AiPromptAccessLevel
{
    All = 1,
    Editors = 2,
    Admins = 3,
}

/// <summary>Records one execution of a <see cref="WikiAiPrompt"/> for audit and usage tracking.</summary>
public sealed class WikiAiPromptExecution : ITenantOwned
{
    private WikiAiPromptExecution() { }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid PromptId { get; private set; }

    public Guid UserId { get; private set; }

    public string InputScope { get; private set; } = string.Empty;

    public Guid? PageId { get; private set; }

    public int InputLength { get; private set; }

    public int OutputLength { get; private set; }

    public int PromptTokens { get; private set; }

    public int CompletionTokens { get; private set; }

    public DateTimeOffset ExecutedAt { get; private set; }

    public static WikiAiPromptExecution Record(
        Guid promptId, Guid userId, string inputScope, Guid? pageId,
        int inputLength, int outputLength, int promptTokens, int completionTokens, DateTimeOffset executedAt)
    {
        return new WikiAiPromptExecution
        {
            Id = Guid.NewGuid(),
            PromptId = promptId,
            UserId = userId,
            InputScope = inputScope,
            PageId = pageId,
            InputLength = inputLength,
            OutputLength = outputLength,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            ExecutedAt = executedAt,
        };
    }
}

/// <summary>
/// A reusable AI prompt template that can be run on selected text or an entire page.
/// Defined by admins; executed by users according to AccessLevel.
/// </summary>
public sealed class WikiAiPrompt : Entity, ITenantOwned
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 500;
    public const int MaxIconLength = 100;
    public const int MaxCategoryLength = 100;
    public const int MaxAiModelLength = 200;

    private WikiAiPrompt() { }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string? Icon { get; private set; }

    public string? Category { get; private set; }

    public string? SystemPrompt { get; private set; }

    public string UserPromptTemplate { get; private set; } = string.Empty;

    public AiPromptInputScope InputScope { get; private set; }

    public AiPromptOutputType OutputType { get; private set; }

    public string? AiModel { get; private set; }

    public double? Temperature { get; private set; }

    public int? MaxOutputTokens { get; private set; }

    public bool IsEnabled { get; private set; }

    public int SortOrder { get; private set; }

    public AiPromptAccessLevel AccessLevel { get; private set; }

    public bool AllowOnSelection { get; private set; }

    public bool AllowOnPage { get; private set; }

    public bool RequiresApplyConfirmation { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; } = 1;

    public static WikiAiPrompt Create(
        string name,
        string? description,
        string? icon,
        string? category,
        string? systemPrompt,
        string userPromptTemplate,
        AiPromptInputScope inputScope,
        AiPromptOutputType outputType,
        string? aiModel,
        double? temperature,
        int? maxOutputTokens,
        AiPromptAccessLevel accessLevel,
        bool allowOnSelection,
        bool allowOnPage,
        bool requiresApplyConfirmation,
        int sortOrder,
        Guid userId,
        DateTimeOffset now)
    {
        return new WikiAiPrompt
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            SystemPrompt = string.IsNullOrWhiteSpace(systemPrompt) ? null : systemPrompt.Trim(),
            UserPromptTemplate = userPromptTemplate,
            InputScope = inputScope,
            OutputType = outputType,
            AiModel = string.IsNullOrWhiteSpace(aiModel) ? null : aiModel.Trim(),
            Temperature = temperature,
            MaxOutputTokens = maxOutputTokens,
            IsEnabled = true,
            SortOrder = sortOrder,
            AccessLevel = accessLevel,
            AllowOnSelection = allowOnSelection,
            AllowOnPage = allowOnPage,
            RequiresApplyConfirmation = requiresApplyConfirmation,
            CreatedBy = userId,
            UpdatedBy = userId,
            CreatedAt = now,
            UpdatedAt = now,
            Revision = 1,
        };
    }

    public void Update(
        string name,
        string? description,
        string? icon,
        string? category,
        string? systemPrompt,
        string userPromptTemplate,
        AiPromptInputScope inputScope,
        AiPromptOutputType outputType,
        string? aiModel,
        double? temperature,
        int? maxOutputTokens,
        AiPromptAccessLevel accessLevel,
        bool allowOnSelection,
        bool allowOnPage,
        bool requiresApplyConfirmation,
        int sortOrder,
        Guid userId,
        DateTimeOffset now)
    {
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
        SystemPrompt = string.IsNullOrWhiteSpace(systemPrompt) ? null : systemPrompt.Trim();
        UserPromptTemplate = userPromptTemplate;
        InputScope = inputScope;
        OutputType = outputType;
        AiModel = string.IsNullOrWhiteSpace(aiModel) ? null : aiModel.Trim();
        Temperature = temperature;
        MaxOutputTokens = maxOutputTokens;
        AccessLevel = accessLevel;
        AllowOnSelection = allowOnSelection;
        AllowOnPage = allowOnPage;
        RequiresApplyConfirmation = requiresApplyConfirmation;
        SortOrder = sortOrder;
        UpdatedBy = userId;
        UpdatedAt = now;
        Revision++;
    }

    public void SetEnabled(bool enabled, Guid userId, DateTimeOffset now)
    {
        IsEnabled = enabled;
        UpdatedBy = userId;
        UpdatedAt = now;
        Revision++;
    }
}
