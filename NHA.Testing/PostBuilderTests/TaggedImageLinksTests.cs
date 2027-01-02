using NHA.Website.Software.Views.Shared.Social;

namespace NHA.Unit.Tests.PostBuilderTests;

[TestClass]
public class TaggedImageLinksTests
{
    [TestMethod]
    [DataRow("<p>image-url</p>")]
    [DataRow("<p data-image-url='picture.png'>Text</p>")]
    [DataRow("<p>Ordinary post</p>")]
    public void FromSummary_WithoutTaggedLinks_ReturnsNoImages(string summary)
    {
        Assert.AreEqual(0, TaggedImageLinks.FromSummary(summary).Count);
    }

    [TestMethod]
    public void FromSummary_PreservesLinkAndImagePairs_WhenOtherLinksArePresent()
    {
        const string summary = "<a href='/user'>User</a><a href='/anime' image-url='anime.png'>Anime</a>" +
                               "<a href='/empty' image-url=''>Empty</a><a href='/game' image-url='game.png'>Game</a>";

        var images = TaggedImageLinks.FromSummary(summary);

        Assert.AreEqual(2, images.Count);
        Assert.AreEqual(("/anime", "anime.png"), images[0]);
        Assert.AreEqual(("/game", "game.png"), images[1]);
    }
}
