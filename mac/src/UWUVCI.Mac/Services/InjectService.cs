using UWUVCI.Core.Injection;
using UWUVCI.Core.N64;

namespace UWUVCI.Mac.Services;

/// <summary>The long running Core operations, behind an interface so view models can be tested.</summary>
public interface IInjectService
{
    /// <summary>Runs a full inject and returns the output title folder.</summary>
    /// <exception cref="OperationCanceledException">Cancelled; takes effect at the next step boundary.</exception>
    Task<string> InjectAsync(InjectRequest request, string outputRoot, string commonKey,
        IProgress<InjectProgress> progress, CancellationToken ct);

    /// <summary>Gets the menu images of a game, from the cache, the image repositories or drawn from its name.</summary>
    Task<GameArtFiles> FetchArtAsync(ArtRequest request, CancellationToken ct);
}

/// <summary><see cref="IInjectService"/> backed by <see cref="WupInjector"/>.</summary>
public sealed class InjectService : IInjectService
{
    private static readonly HttpClient ArtClient = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = InputGuard.MaxSmallFileBytes,
    };

    /// <inheritdoc />
    public Task<GameArtFiles> FetchArtAsync(ArtRequest request, CancellationToken ct) =>
        GameArt.FetchAsync(ArtClient, AppPaths.ImagesDir, request, ct);

    /// <inheritdoc />
    public async Task<string> InjectAsync(InjectRequest request, string outputRoot, string commonKey,
        IProgress<InjectProgress> progress, CancellationToken ct)
    {
        if (request.Console == GameConsole.N64)
        {
            progress.Report(new InjectProgress(5, "Getting the Our64 files (only the first time)..."));
            try
            {
                request = request with { Our64Dir = await Our64Release.FetchAsync(AppPaths.Our64Dir, null, ct).ConfigureAwait(false) };
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !ct.IsCancellationRequested)
            {
                throw new IOException("The Our64 files could not be downloaded from GitHub. Check the connection and try again.", e);
            }
        }
        return await Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(outputRoot);
            return WupInjector.Run(request, outputRoot, commonKey, new CancelCheck(progress, ct));
        }, ct).ConfigureAwait(false);
    }

    /// <summary>Core reports progress synchronously between steps, so throwing here aborts at the next boundary.</summary>
    private sealed class CancelCheck(IProgress<InjectProgress> inner, CancellationToken ct) : IProgress<InjectProgress>
    {
        public void Report(InjectProgress value)
        {
            ct.ThrowIfCancellationRequested();
            inner.Report(value);
        }
    }
}
