using System.Net;
using System.Text.RegularExpressions;

namespace NHA.Website.Software.Views.Shared;

public static class GenrePreview
{
    public static string Summary(string? summary)
    {
        var text = WebUtility.HtmlDecode(Regex.Replace(summary ?? string.Empty, "<.*?>", " "));
        text = Regex.Replace(text, @"\s+", " ").Trim();
        if (string.IsNullOrEmpty(text))
            return "No summary available.";

        return text.Length > 180 ? text[..180].TrimEnd() + "…" : text;
    }
}
