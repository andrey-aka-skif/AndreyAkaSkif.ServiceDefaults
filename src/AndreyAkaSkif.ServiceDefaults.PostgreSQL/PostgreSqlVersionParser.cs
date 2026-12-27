namespace AndreyAkaSkif.ServiceDefaults.PostgreSQL;

/// <summary>
/// Выделяет версию выпуска PostgreSQL из полной строки версии
/// </summary>
internal static class PostgreSqlVersionParser
{
    public static string Parse(string fullVersion)
    {
        ArgumentNullException.ThrowIfNull(fullVersion);

        var token = fullVersion.AsSpan().Trim();
        var tokenEnd = 0;
        while (tokenEnd < token.Length && !char.IsWhiteSpace(token[tokenEnd]))
            tokenEnd++;

        token = token[..tokenEnd];

        var suffixStart = token.IndexOfAny('+', '-');
        if (suffixStart >= 0)
            token = token[..suffixStart];

        return token.Length == 0 ? fullVersion : token.ToString();
    }
}
