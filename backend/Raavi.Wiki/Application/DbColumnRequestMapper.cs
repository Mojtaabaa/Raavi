using Raavi.Application.Common;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application;

internal static class DbColumnRequestMapper
{
    public static Result<IReadOnlyList<DbColumnInput>> ToInputs(DbColumnRequest[]? requests)
    {
        var list = new List<DbColumnInput>();
        foreach (var c in requests ?? [])
        {
            if (!Enum.TryParse<DbColumnType>(c.Type, true, out var type) || !Enum.IsDefined(type))
            {
                return Result<IReadOnlyList<DbColumnInput>>.Failure(DatabaseService.ColumnInvalid);
            }

            list.Add(new DbColumnInput(c.Id, c.Name, type, c.Options?.Select(o => new DbOptionInput(o.Id, o.Label)).ToList(), c.Required ?? false, c.OnRequestForm));
        }

        return Result<IReadOnlyList<DbColumnInput>>.Success(list);
    }
}