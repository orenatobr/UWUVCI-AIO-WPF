using UWUVCI.Core.Injection;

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

    /// <summary>Gets the community's ini of a game by its header code, or null when there is none.</summary>
    Task<string?> FetchIniAsync(string gameCode, CancellationToken ct);

    /// <summary>Downloads and decrypts a base into <paramref name="destDir"/>.</summary>
    Task DownloadBaseAsync(string titleId, string titleKey, string commonKey, string destDir,
        IProgress<InjectProgress> progress, CancellationToken ct);
}

/// <summary><see cref="IInjectService"/> backed by <see cref="WupInjector"/> and <see cref="BaseProvider"/>.</summary>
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
    public Task<string?> FetchIniAsync(string gameCode, CancellationToken ct) =>
        GameIni.FetchAsync(ArtClient, AppPaths.ImagesDir, gameCode, ct);

    /// <inheritdoc />
    public Task<string> InjectAsync(InjectRequest request, string outputRoot, string commonKey,
        IProgress<InjectProgress> progress, CancellationToken ct) =>
        Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(outputRoot);
            return WupInjector.Run(request, outputRoot, commonKey, new CancelCheck(progress, ct));
        }, ct);

    /// <inheritdoc />
    public Task DownloadBaseAsync(string titleId, string titleKey, string commonKey, string destDir,
        IProgress<InjectProgress> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(destDir);
        return BaseProvider.DownloadAsync(titleId, titleKey, commonKey, destDir, progress, ct);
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
