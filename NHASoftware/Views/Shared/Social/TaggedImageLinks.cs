using HtmlAgilityPack;

namespace NHA.Website.Software.Views.Shared.Social;

public static class TaggedImageLinks
{
    public static IReadOnlyList<(string Href, string ImageUrl)> FromSummary(string summary)
    {
        var document = new HtmlDocument();
        document.LoadHtml(summary);

        return document.DocumentNode.SelectNodes("//a[@image-url]")?
            .Select(node => (Href: node.GetAttributeValue("href", ""), ImageUrl: node.GetAttributeValue("image-url", "")))
            .Where(link => !string.IsNullOrEmpty(link.ImageUrl))
            .ToList() ?? [];
    }
}
