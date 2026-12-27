namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Выделяет версию выпуска из полной строки версии
/// </summary>
internal static class ReleaseVersionParser
{
    /// <summary>
    /// Возвращает версию выпуска из полной строки версии
    /// </summary>
    /// <remarks>
    /// Берётся первый токен до пробела, затем отсекается всё начиная с первого
    /// символа <c>+</c> или <c>-</c>. Для пустой строки и строки без токена
    /// возвращается <see langword="null"/>.
    /// </remarks>
    public static string? Parse(string? fullVersion)
    {
        if (string.IsNullOrWhiteSpace(fullVersion))
            return null;

        var token = fullVersion.AsSpan().Trim();

        var tokenEnd = 0;
        while (tokenEnd < token.Length && !char.IsWhiteSpace(token[tokenEnd]))
            tokenEnd++;

        token = token[..tokenEnd];

        var suffixStart = token.IndexOfAny('+', '-');
        if (suffixStart >= 0)
            token = token[..suffixStart];

        return token.Length == 0 ? null : token.ToString();
    }
}
