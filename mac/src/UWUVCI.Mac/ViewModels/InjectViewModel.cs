using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using UWUVCI.Core.Injection;
using UWUVCI.Core.N64;
using UWUVCI.Core.Nes;
using UWUVCI.Core.Snes;
using UWUVCI.Mac.Services;

namespace UWUVCI.Mac.ViewModels;

/// <summary>Where the inject job is.</summary>
public enum InjectPhase
{
    /// <summary>The user is filling in the form.</summary>
    Editing,
    /// <summary>An inject is running.</summary>
    Running,
    /// <summary>The inject finished.</summary>
    Done,
}

/// <summary>Everything the user decides for one inject, plus the run itself.</summary>
public sealed partial class InjectViewModel : ObservableObject
{
    private const int MaxNameLength = 100;

    private readonly IInjectService _service;
    private readonly SettingsViewModel _settings;
    private readonly ILogger _log;
    private CancellationTokenSource? _cts;
    private RomDetection? _detection;

    /// <summary>Creates the view model.</summary>
    /// <param name="service">Runs injects and finds artwork.</param>
    /// <param name="settings">Source of the common key and the remembered output folder.</param>
    /// <param name="log">Optional logger.</param>
    public InjectViewModel(IInjectService service, SettingsViewModel settings, ILogger? log = null)
    {
        _service = service;
        _settings = settings;
        _log = log ?? NullLogger.Instance;
        Icon = new ImageSlot("Icon", "Shown in the Wii U menu, 128 x 128");
        TvBoot = new ImageSlot("TV boot screen", "1280 x 720");
        DrcBoot = new ImageSlot("GamePad boot screen", "854 x 480, defaults to the TV image");
        Logo = new ImageSlot("Logo", "170 x 42");
        foreach (var slot in ImageSlots) slot.Changed += (_, _) => Revalidate();
        TvBoot.Changed += (_, _) => OnTvBootChanged();
        _outputDir = settings.OutputDir;
        settings.PropertyChanged += OnSettingsChanged;
    }

    // ---- Console ----

    private GameConsole _console = GameConsole.N64;

    /// <summary>The console of this job, NES, SNES, N64 or Genesis. Changing it forgets the ROM and what was filled in from it.</summary>
    public GameConsole Console
    {
        get => _console;
        set
        {
            if (_console == value) return;
            _console = value;
            ClearRom();
            Revalidate();
        }
    }

    /// <summary>True for a NES job.</summary>
    public bool IsNes => Console == GameConsole.Nes;

    /// <summary>True for a SNES job.</summary>
    public bool IsSnes => Console == GameConsole.Snes;

    /// <summary>What the drop zone accepts.</summary>
    public string RomHint => Console switch
    {
        GameConsole.Nes => "Accepts .nes up to 8 MiB",
        GameConsole.Genesis => "Accepts .md, .gen and .bin up to 8 MiB",
        GameConsole.Snes => "Accepts .sfc and .smc up to 16 MiB",
        _ => "Accepts .z64, .v64 and .n64 up to 128 MiB",
    };

    // ---- ROM ----

    /// <summary>Why the chosen ROM was refused, or null.</summary>
    [ObservableProperty]
    private string? _romError;

    /// <summary>The detected ROM, or null.</summary>
    public RomDetection? Detection => _detection;

    /// <summary>True when a ROM is loaded.</summary>
    public bool IsRomValid => _detection is not null;

    /// <summary>File name of the ROM.</summary>
    public string RomFileName => _detection is null ? "" : Path.GetFileName(_detection.Path);

    /// <summary>Game name from the database or ROM header.</summary>
    public string RomName => _detection?.Name ?? "";

    /// <summary>True when the ROM was found in the game database.</summary>
    public bool RomInDatabase => _detection?.InDatabase ?? false;

    /// <summary>Region in words.</summary>
    public string RomRegion => _detection?.Region switch { null => "", "USA" => "United States", var r => r };

    /// <summary>What to say when the ROM is not a known one.</summary>
    public string UnknownRomNote => Console switch
    {
        GameConsole.Genesis => "Genesis games need no settings of their own: the emulator reads the region and the pad from the ROM.",
        GameConsole.Nes => "Not one of the measured games: it runs with two controllers and the top and bottom lines trimmed.",
        GameConsole.Snes => "Not one of the measured games: it runs with two controllers.",
        _ => "Not in the game database. The header title is used.",
    };

    /// <summary>Number of players, when known.</summary>
    public string RomPlayers => (_detection?.Nes?.Players ?? _detection?.Snes?.Players ?? _detection?.Game?.Players) is { } n and > 0 ? n.ToString() : "Not known";

    /// <summary>How the picture will look.</summary>
    public string RomPicture
    {
        get
        {
            if (_detection is null) return "";
            if (Console == GameConsole.Genesis) return "4:3, sharp pixels, without the black margins the game draws, measured while it plays";
            if (IsNes)
                return (_detection.Nes ?? NesGames.Default).Overscan switch
                {
                    NesOverscan.None => "4:3, without the black lines the game draws, measured while it plays",
                    NesOverscan.Vertical => "4:3, without the top and bottom lines a TV did not show, nor the black ones the game draws",
                    NesOverscan.Horizontal => "4:3, without the side columns a TV did not show, nor the black lines the game draws",
                    _ => "4:3, without the borders a TV did not show, nor the black lines the game draws",
                };
            if (IsSnes) return "4:3, without the black lines the game draws, measured while it plays";
            return Our64Game.Find(_detection.GameCode) is { } game
                ? $"4:3 at {game.Resolution}, with the black margins the game keeps during play trimmed"
                : $"4:3 at {Our64Game.Default.Resolution}, with the usual overscan margin trimmed (game not measured)";
        }
    }

    /// <summary>Detects a ROM of the console and fills the detection card.</summary>
    public void SetRom(string? path)
    {
        _detection = RomDetector.Detect(path, out var error, Console);
        RomError = _detection is null ? error ?? "Choose a ROM." : null;
        Revalidate();
        _ = FillDetailsAsync();
    }

    // What this class filled in, so the next ROM can replace it and leave the user's own choices alone.
    private string? _autoName;
    private readonly Dictionary<ImageSlot, string> _autoImages = [];

    /// <summary>Fills the name from the ROM, then the images when they arrive.</summary>
    private async Task FillDetailsAsync()
    {
        var detection = _detection;
        ForgetAutoImages();
        ArtStatus = "";
        if (GameName.Length == 0 || GameName == _autoName) GameName = _autoName = IsRomValid ? detection!.MenuName : "";
        if (detection is null || !IsRomValid) return;

        ArtStatus = "Looking for artwork...";
        var art = new GameArtFiles(null, null, null, "No artwork could be prepared. You can choose your own images.");
        try
        {
            art = await _service.FetchArtAsync(detection.ArtRequest, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception e)
        {
            // Artwork is optional: nothing here may stop an inject.
            _log.LogWarning("Artwork fetch failed: {Type}", e.GetType().Name);
        }
        // Another ROM was chosen while this one was downloading.
        if (!ReferenceEquals(detection, _detection)) return;

        Fill(Icon, art.Icon);
        Fill(TvBoot, art.TvBoot);
        // Only beside our own TV image: an empty GamePad slot already follows the user's.
        if (_autoImages.ContainsKey(TvBoot)) Fill(DrcBoot, art.TvBoot);
        Fill(Logo, art.Logo);
        ArtStatus = art.Note;
    }

    private void Fill(ImageSlot slot, string? file)
    {
        if (file is null || slot.HasImage) return;
        slot.Set(file);
        if (slot.Path is { } path) _autoImages[slot] = path;
    }

    private void ForgetAutoImages()
    {
        foreach (var (slot, path) in _autoImages.ToArray())
            if (slot.Path == path) slot.Clear();
        _autoImages.Clear();
    }

    // A TV image of the user's own must also reach the GamePad.
    private void OnTvBootChanged()
    {
        if (_autoImages.TryGetValue(TvBoot, out var tv) && TvBoot.Path != tv
            && _autoImages.TryGetValue(DrcBoot, out var drc) && DrcBoot.Path == drc)
            DrcBoot.Clear();
    }

    // ---- Details ----

    /// <summary>Game name; use | for a second line.</summary>
    [ObservableProperty]
    private string _gameName = "";

    /// <summary>What happened to the automatic artwork, or empty.</summary>
    [ObservableProperty]
    private string _artStatus = "";

    /// <summary>Menu icon.</summary>
    public ImageSlot Icon { get; }

    /// <summary>TV boot screen.</summary>
    public ImageSlot TvBoot { get; }

    /// <summary>GamePad boot screen.</summary>
    public ImageSlot DrcBoot { get; }

    /// <summary>Boot logo.</summary>
    public ImageSlot Logo { get; }

    /// <summary>All image slots in display order.</summary>
    public ImageSlot[] ImageSlots => [Icon, TvBoot, DrcBoot, Logo];

    /// <summary>Validation message for the name, or null (also null while empty).</summary>
    public string? GameNameError => GameName.Any(char.IsControl)
        ? "The name cannot contain line breaks. Use | for a second line."
        : GameName.Count(c => c == '|') > 1 ? "Use | at most once, for a second line."
        : GameName.Length > MaxNameLength ? $"Keep the name under {MaxNameLength} characters."
        : null;

    /// <summary>True when the name and the images are acceptable.</summary>
    public bool IsDetailsValid =>
        GameName.Trim().Length > 0 && GameNameError is null && ImageSlots.All(s => s.Error is null);

    partial void OnGameNameChanged(string value) => Revalidate();

    // ---- Output ----

    /// <summary>Folder that receives the finished title.</summary>
    [ObservableProperty]
    private string _outputDir;

    /// <summary>Why the output folder is refused, or null.</summary>
    public string? OutputError => InputGuard.CheckOutputFolder(OutputDir).Error;

    /// <summary>True when the output folder is acceptable.</summary>
    public bool IsOutputValid => OutputError is null;

    /// <summary>Sets and remembers the output folder.</summary>
    public void SetOutput(string? path)
    {
        OutputDir = path ?? "";
    }

    partial void OnOutputDirChanged(string value)
    {
        if (IsOutputValid) _settings.RememberOutputDir(InputGuard.Absolute(value)!);
        Revalidate();
    }

    // ---- Run ----

    /// <summary>Current phase.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning))]
    private InjectPhase _phase;

    /// <summary>0 to 100.</summary>
    [ObservableProperty]
    private int _percent;

    /// <summary>Latest step message from the injector.</summary>
    [ObservableProperty]
    private string _progressMessage = "";

    /// <summary>Last failure, shown above the Inject button.</summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>The finished title folder.</summary>
    [ObservableProperty]
    private string? _resultPath;

    /// <summary>True while injecting.</summary>
    public bool IsRunning => Phase == InjectPhase.Running;

    /// <summary>True when a common key is saved in Settings.</summary>
    public bool HasCommonKey => _settings.IsKeyValid;

    /// <summary>True when every input is valid and nothing is running.</summary>
    public bool CanInject =>
        Phase == InjectPhase.Editing && IsRomValid && IsDetailsValid && IsOutputValid && HasCommonKey;

    partial void OnPhaseChanged(InjectPhase value) => Revalidate();

    /// <summary>Runs the inject on a background task.</summary>
    [RelayCommand(CanExecute = nameof(CanInject))]
    private async Task InjectAsync()
    {
        var commonKey = _settings.ValidKeyOrEmpty;
        var output = InputGuard.Absolute(OutputDir)!;
        var cts = _cts = new CancellationTokenSource();
        Phase = InjectPhase.Running;
        ErrorMessage = null;
        Percent = 0;
        ProgressMessage = "Starting...";
        try
        {
            _log.LogInformation("Inject started: {Game}", GameName);
            ResultPath = await _service.InjectAsync(BuildRequest(), output, commonKey, NewProgress(), cts.Token)
                .ConfigureAwait(true);
            Percent = 100;
            ProgressMessage = "Done";
            Phase = InjectPhase.Done;
            _log.LogInformation("Inject finished");
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Cancelled.";
            Phase = InjectPhase.Editing;
            _log.LogInformation("Inject cancelled");
        }
        catch (Exception e)
        {
            ErrorMessage = Describe(e, "inject", commonKey);
            Phase = InjectPhase.Editing;
        }
        finally
        {
            cts.Dispose();
            _cts = null;
        }
    }

    /// <summary>Cancels a running inject at the next step boundary.</summary>
    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    private void ClearRom()
    {
        _detection = null;
        RomError = null;
        GameName = "";
        ArtStatus = "";
        _autoName = null;
        _autoImages.Clear();
        foreach (var s in ImageSlots) s.Clear();
    }

    /// <summary>Clears the job for "Inject another". The console and output folder stay.</summary>
    public void Reset()
    {
        ClearRom();
        ResultPath = null;
        ErrorMessage = null;
        Percent = 0;
        ProgressMessage = "";
        Phase = InjectPhase.Editing;
        Revalidate();
    }

    internal InjectRequest BuildRequest() => new(Console, _detection!.Path, GameName.Trim())
    {
        IconPath = Icon.Path,
        TvBootPath = TvBoot.Path,
        DrcBootPath = DrcBoot.Path,
        LogoPath = Logo.Path,
    };

    private Progress<InjectProgress> NewProgress() => new(p =>
    {
        Percent = Math.Clamp(p.Percent, 0, 100);
        ProgressMessage = p.Message;
    });

    /// <summary>Turns an exception into a user message. Known failure types keep their text, others are generic.</summary>
    private string Describe(Exception e, string what, params string[] secrets)
    {
        _log.LogError("{What} failed: {Type}", what, e.GetType().Name);
        if (e is not (InvalidDataException or IOException or ArgumentException or NotSupportedException
            or UnauthorizedAccessException))
            return $"The {what} failed unexpectedly. See ~/Library/Logs/UWUVCI/uwuvci.log.";
        var msg = e.Message;
        foreach (var s in secrets.Where(s => s.Length > 0)) msg = msg.Replace(s, "***", StringComparison.OrdinalIgnoreCase);
        return msg;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.CommonKey) or nameof(SettingsViewModel.IsKeyValid))
        {
            Revalidate();
        }
    }

    /// <summary>Notifies every derived property after any input changed.</summary>
    private void Revalidate()
    {
        foreach (var n in new[]
        {
            nameof(Detection), nameof(IsRomValid), nameof(RomFileName), nameof(RomName), nameof(RomInDatabase), nameof(RomRegion),
            nameof(Console), nameof(IsNes), nameof(IsSnes), nameof(RomHint), nameof(UnknownRomNote), nameof(RomPlayers), nameof(RomPicture),
            nameof(GameNameError), nameof(IsDetailsValid), nameof(OutputError), nameof(IsOutputValid), nameof(HasCommonKey), nameof(CanInject),
        })
            OnPropertyChanged(n);
        InjectCommand.NotifyCanExecuteChanged();
    }
}
