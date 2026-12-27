using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Common;
using Raavi.Wiki.Application;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application.AgentOperations;

public sealed class WikiPageRestrictionsSetAgentOperationHandler(PageService pages) : IAgentOperationHandler
{
    public string OperationType => AgentOperationTypes.WikiPageRestrictionsSet;

    public async Task<Result<JsonElement>> NormalizeArgumentsAsync(JsonElement raw, CancellationToken cancellationToken)
    {
        var obj = WikiAgentOperationSupport.RequireObject(raw);
        if (!obj.IsSuccess)
        {
            return Result<JsonElement>.Failure(obj.Error!);
        }

        var pageId = WikiAgentOperationSupport.ParsePageId(raw);
        if (!pageId.IsSuccess)
        {
            return Result<JsonElement>.Failure(pageId.Error!);
        }

        var subjects = ParseRestrictionArgs(raw);
        if (!subjects.IsSuccess)
        {
            return Result<JsonElement>.Failure(subjects.Error!);
        }

        var current = await pages.GetRestrictionsAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!current.IsSuccess)
        {
            return Result<JsonElement>.Failure(current.Error!);
        }

        var page = await pages.GetAsync(pageId.Value, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<JsonElement>.Failure(page.Error!);
        }

        static object[] Map(List<RestrictionSubjectRequest> list) =>
            list.Select(s => new { subjectType = s.SubjectType.ToString(), subjectId = s.SubjectId }).ToArray();

        var normalized = JsonSerializer.SerializeToElement(new
        {
            pageId = pageId.Value,
            view = Map(subjects.Value.View),
            edit = Map(subjects.Value.Edit),
            pageTitle = page.Value.Title,
            spaceKey = page.Value.SpaceKey,
        });
        return Result<JsonElement>.Success(normalized);
    }

    public async Task<Result<AgentOperationPreview>> PreviewAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var current = await pages.GetRestrictionsAsync(pageId, cancellationToken).ConfigureAwait(false);
        if (!current.IsSuccess)
        {
            return Result<AgentOperationPreview>.Failure(current.Error!);
        }

        var view = DeserializeSubjects(arguments.GetProperty("view"));
        var edit = DeserializeSubjects(arguments.GetProperty("edit"));
        var preview = JsonSerializer.SerializeToElement(new
        {
            pageId,
            pageTitle = arguments.GetProperty("pageTitle").GetString(),
            spaceKey = arguments.GetProperty("spaceKey").GetString(),
            before = new
            {
                view = current.Value.View.Select(s => new { s.SubjectType, s.SubjectId, s.Name }).ToList(),
                edit = current.Value.Edit.Select(s => new { s.SubjectType, s.SubjectId, s.Name }).ToList(),
            },
            after = new { view, edit },
        });

        var summary = $"Set page restrictions on \"{arguments.GetProperty("pageTitle").GetString()}\"";
        return Result<AgentOperationPreview>.Success(new AgentOperationPreview(summary, preview));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var pageId = arguments.GetProperty("pageId").GetGuid();
        var view = DeserializeSubjects(arguments.GetProperty("view"));
        var edit = DeserializeSubjects(arguments.GetProperty("edit"));
        var updated = await pages.ReplaceRestrictionsAsync(pageId, new ReplaceRestrictionsRequest(view, edit), cancellationToken).ConfigureAwait(false);
        if (!updated.IsSuccess)
        {
            return Result<AgentOperationCommitResult>.Failure(updated.Error!);
        }

        var result = JsonSerializer.SerializeToElement(new
        {
            pageId,
            viewCount = updated.Value.View.Count,
            editCount = updated.Value.Edit.Count,
        });
        return Result<AgentOperationCommitResult>.Success(new AgentOperationCommitResult(result));
    }

    private static Result<(List<RestrictionSubjectRequest> View, List<RestrictionSubjectRequest> Edit)> ParseRestrictionArgs(JsonElement raw)
    {
        var view = ParseSubjectList(raw, "view");
        if (!view.IsSuccess)
        {
            return Result<(List<RestrictionSubjectRequest>, List<RestrictionSubjectRequest>)>.Failure(view.Error!);
        }

        var edit = ParseSubjectList(raw, "edit");
        if (!edit.IsSuccess)
        {
            return Result<(List<RestrictionSubjectRequest>, List<RestrictionSubjectRequest>)>.Failure(edit.Error!);
        }

        return Result<(List<RestrictionSubjectRequest>, List<RestrictionSubjectRequest>)>.Success((view.Value!, edit.Value!));
    }

    private static Result<List<RestrictionSubjectRequest>> ParseSubjectList(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return Result<List<RestrictionSubjectRequest>>.Failure(new Error("agent.args_invalid", $"{name} must be an array."));
        }

        var list = new List<RestrictionSubjectRequest>();
        foreach (var el in arr.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object)
            {
                return Result<List<RestrictionSubjectRequest>>.Failure(new Error("agent.args_invalid", $"{name} entries must be objects."));
            }

            if (!el.TryGetProperty("subjectType", out var st) || st.ValueKind != JsonValueKind.String || !Enum.TryParse<PermissionSubjectType>(st.GetString(), ignoreCase: true, out var subjectType))
            {
                return Result<List<RestrictionSubjectRequest>>.Failure(new Error("agent.args_invalid", "subjectType must be User or Group."));
            }

            if (!el.TryGetProperty("subjectId", out var idEl) || idEl.ValueKind != JsonValueKind.String || !Guid.TryParse(idEl.GetString(), out var subjectId))
            {
                return Result<List<RestrictionSubjectRequest>>.Failure(new Error("agent.args_invalid", "subjectId must be a UUID."));
            }

            if (subjectType == PermissionSubjectType.AllMembers)
            {
                return Result<List<RestrictionSubjectRequest>>.Failure(new Error("agent.args_invalid", "AllMembers is not allowed in restrictions."));
            }

            list.Add(new RestrictionSubjectRequest(subjectType, subjectId));
        }

        return Result<List<RestrictionSubjectRequest>>.Success(list);
    }

    private static List<RestrictionSubjectRequest> DeserializeSubjects(JsonElement arr)
    {
        var list = new List<RestrictionSubjectRequest>();
        foreach (var el in arr.EnumerateArray())
        {
            list.Add(new RestrictionSubjectRequest(
                Enum.Parse<PermissionSubjectType>(el.GetProperty("subjectType").GetString()!, true),
                el.GetProperty("subjectId").GetGuid()));
        }

        return list;
    }
}