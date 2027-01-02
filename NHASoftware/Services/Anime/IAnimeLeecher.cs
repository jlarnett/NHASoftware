using Hangfire;

namespace NHA.Website.Software.Services.Anime
{
    public interface IAnimeLeecher
    {
        [DisableConcurrentExecution(60)]
        Task LoadExternalAnime();
    }
}
