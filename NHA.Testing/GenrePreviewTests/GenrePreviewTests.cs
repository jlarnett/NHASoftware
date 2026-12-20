using NHA.Website.Software.Views.Shared;

namespace NHA.Unit.Tests.GenrePreviewTests;

[TestClass]
public class GenrePreviewTests
{
    [TestMethod]
    public void Summary_StripsMarkupDecodesEntitiesAndNormalizesWhitespace()
    {
        Assert.AreEqual("A & B", GenrePreview.Summary("<p>A &amp;\n B</p>"));
    }

    [TestMethod]
    public void Summary_UsesFallbackForEmptyContent()
    {
        Assert.AreEqual("No summary available.", GenrePreview.Summary("<p> </p>"));
    }

    [TestMethod]
    public void Summary_TruncatesLongText()
    {
        var text = new string('a', 181);

        Assert.AreEqual(new string('a', 180) + "…", GenrePreview.Summary(text));
    }
}