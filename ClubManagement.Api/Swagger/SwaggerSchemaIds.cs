namespace ClubManagement.Api.Swagger;

/// <summary>
/// Schema names for the Swagger document. Several areas have classes with the same name
/// (BackOffice.MemberDto and FrontOffice.MemberDto, for example), and Swagger's default of the
/// bare class name makes it fail with "The same schemaId is already used". Project classes are
/// named with their area instead: ClubManagement.Models.BackOffice.MemberDto becomes
/// BackOffice.MemberDto. This only changes the documentation, not the JSON the API sends.
/// </summary>
public static class SwaggerSchemaIds
{
    public static string For(Type type)
    {
        var name = type.Name;
        var tick = name.IndexOf('`');
        if (tick >= 0)
        {
            name = name[..tick];
        }

        if (type.IsGenericType)
        {
            name += "Of" + string.Join("And", type.GetGenericArguments().Select(For));
        }

        if (type.IsNested && type.DeclaringType is not null)
        {
            return For(type.DeclaringType) + "." + name;
        }

        var area = AreaOf(type.Namespace);
        return area.Length == 0 ? name : area + "." + name;
    }

    // ClubManagement.Models.BackOffice -> BackOffice; ClubManagement.Models -> "";
    // ClubManagement.Api.Services -> Api.Services; System.* and other libraries -> "".
    private static string AreaOf(string? ns)
    {
        const string root = "ClubManagement.";
        const string models = "Models";
        if (ns is null || !ns.StartsWith(root, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var rest = ns[root.Length..];
        if (rest == models)
        {
            return string.Empty;
        }

        return rest.StartsWith(models + ".", StringComparison.Ordinal) ? rest[(models.Length + 1)..] : rest;
    }
}
