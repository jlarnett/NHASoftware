using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NHA.Website.Software.Controllers.AnimeControllers;

namespace NHA.Unit.Tests.AnimeControllerTests;

[TestClass]
public class EpisodeAuthorizationTests
{
    [TestMethod]
    public async Task EpisodeEditAndDeleteActions_RequireAuthenticatedUsers()
    {
        using var services = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider();
        var policyProvider = services.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        var signedIn = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-1")], "test"));
        var actions = typeof(AnimeController).GetMethods()
            .Where(method => method.Name is nameof(AnimeController.ModifyEpisode) or nameof(AnimeController.DeleteEpisode) or nameof(AnimeController.DeleteEpisodeConfirmed))
            .ToArray();

        Assert.AreEqual(4, actions.Length);
        foreach (var action in actions)
        {
            var metadata = action.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToArray();
            var policy = await AuthorizationPolicy.CombineAsync(policyProvider, metadata);
            Assert.IsNotNull(policy, $"{action} has no authorization policy.");
            Assert.IsFalse((await authorization.AuthorizeAsync(anonymous, null, policy)).Succeeded, $"{action} allowed a guest.");
            Assert.IsTrue((await authorization.AuthorizeAsync(signedIn, null, policy)).Succeeded, $"{action} rejected a signed-in user.");
        }
    }
}
