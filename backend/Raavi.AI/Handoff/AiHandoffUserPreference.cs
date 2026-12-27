using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.AI.Handoff;

public sealed class AiHandoffUserPreference : Entity, ITenantOwned
{
    public const int MaxPromptLength = 8000;

    private AiHandoffUserPreference() { }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? PreferredProviderId { get; private set; }

    public Guid? LastProviderId { get; private set; }

    public string? DefaultPrompt { get; private set; }

    public bool ConfirmBeforeTransfer { get; private set; }

    public static AiHandoffUserPreference Create(Guid userId, DateTimeOffset now) => new() { UserId = userId };

    public void Update(Guid? preferredProviderId, Guid? lastProviderId, string? defaultPrompt, bool confirmBeforeTransfer)
    {
        PreferredProviderId = preferredProviderId;
        LastProviderId = lastProviderId;
        var prompt = (defaultPrompt ?? string.Empty).Trim();
        if (prompt.Length > MaxPromptLength)
        {
            throw new DomainException("handoff.prompt_too_long", $"Default prompt must be at most {MaxPromptLength} characters.");
        }

        DefaultPrompt = prompt.Length == 0 ? null : prompt;
        ConfirmBeforeTransfer = confirmBeforeTransfer;
    }
}