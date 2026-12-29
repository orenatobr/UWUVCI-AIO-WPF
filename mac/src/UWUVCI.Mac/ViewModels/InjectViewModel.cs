using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using UWUVCI.Core.Injection;
using UWUVCI.Core.Compat;
using UWUVCI.Core.N64;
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

/// <summary>Internal render size: what suits the game, the engine's own 640 x 480, or 864 x 648.</summary>
public enum ResolutionChoice
{
    /// <summary>864 x 648, or 640 x 480 for a game that reads the screen back.</summary>
    Auto,
    /// <summary>640 x 480, the engine's own size.</summary>
    Original,
    /// <summary>864 x 648 for every game, the largest size that has run on a Wii U.</summary>
    Sharp,
}

/// <summary>One entry of the base dropdown. A null base is the "Choose a base..." placeholder.</summary>
/// <param name="Base">The base, or null for the placeholder.</param>
public sealed record BaseOption(N64Base? Base)
{
    /// <summary>Text shown in the dropdown.</summary>
    public string Label => Base?.DisplayName ?? "Choose a base...";
}

/// <summary>Everything the user decides for one inject, plus the run itself.</summary>
public sealed partial class InjectViewModel : ObservableObject
{
    private const int MaxNameLength = 100;

    private readonly IInjectService _service;
    private readonly SettingsViewModel _settings;
    private readonly string _basesRoot;
    private readonly BaseOption[] _options;
    private readonly ILogger _log;
    private CancellationTokenSource? _cts;
    private RomDetection? _detection;

    /// <summary>Creates the view model.</summary>
    /// <param name="service">Runs injects and downloads.</param>
    /// <param name="settings">Source of the common key and the remembered output folder.</param>
    /// <param name="basesRoot">Folder that receives downloaded bases.</param>
    /// <param name="log">Optional logger.</param>
    /// <param name="bases">The bases offered in the dropdown, the embedded N64 list by default.</param>
    public InjectViewModel(IInjectService service, SettingsViewModel settings, string basesRoot, ILogger? log = null,
        IReadOnlyList<N64Base>? bases = null)
    {
        _options =
        [
            new BaseOption(null),
            .. (bases ?? N64Bases.All)
                .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ThenBy(b => b.Region, StringComparer.Ordinal)
                .Select(b => new BaseOption(b)),
        ];
        _selectedOption = _options[0];
        _service = service;
        _settings = settings;
        _basesRoot = basesRoot;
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

    /// <summary>The console of this job, N64 or SNES. Changing it forgets the ROM and what was filled in from it.</summary>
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

    /// <summary>True for an N64 job.</summary>
    public bool IsN64 => Console == GameConsole.N64;

    /// <summary>True for a SNES job.</summary>
    public bool IsSnes => Console == GameConsole.Snes;

    /// <summary>True when the console injects into a Virtual Console base the user supplies.</summary>
    public bool NeedsBase => IsN64;

    /// <summary>What the drop zone accepts.</summary>
    public string RomHint => IsSnes ? "Accepts .sfc and .smc up to 16 MiB" : "Accepts .z64, .v64 and .n64 up to 128 MiB";

    // ---- ROM ----

    /// <summary>Why the chosen ROM was refused, or null.</summary>
    [ObservableProperty]
    private string? _romError;

    /// <summary>True while the ini preview panel is expanded.</summary>
    [ObservableProperty]
    private bool _isIniPreviewOpen;

    /// <summary>The detected ROM, or null.</summary>
    public RomDetection? Detection => _detection;

    /// <summary>True when a ROM is loaded and its game can be injected.</summary>
    public bool IsRomValid => _detection is not null && _detection.Compat?.IsBlocked != true;

    /// <summary>True when a ROM is loaded, supported or not.</summary>
    public bool HasRom => _detection is not null;

    /// <summary>What the compatibility list says about the ROM and which base to use.</summary>
    public string CompatSummary
    {
        get
        {
            if (_detection?.Compat is not { } c) return "";
            if (c.Status == CompatStatus.Unlisted)
                return "Not in the UWUVCI compatibility list yet, so it is untested. Pick any base.";
            if (c.IsBlocked || c.Bases.Count == 0) return "";
            var documented = c.Bases[0];
            var offered = Recommended()?.Base;
            var text = documented.Status == CompatStatus.Working ? "Works." : "Works with issues.";
            text += $" Recommended base: {documented.DisplayName}.";
            if (offered is null)
                text += " This app cannot download it: use a decrypted base folder.";
            else if (offered.DisplayName != documented.DisplayName)
                text += $" This app cannot download it, so {offered.DisplayName}, also reported to run it, is selected.";
            else if (Recommended() is { } chosen && !BaseReady(chosen))
                text += " It downloads as soon as you type its title key, which is asked only once.";
            return documented.Note.Length == 0 ? text : $"{text}\nReported: {documented.Note}";
        }
    }

    // The documented base is chosen even when it is not on disk and has no saved key: it then asks for the key, and downloads
    // the moment a matching one is typed. Bases that are ready only come first among those that are equally good.
    private BaseOption? Recommended() => _detection?.Compat is not { } compat ? null : CompatList.Pick(
        compat.Bases, _options.Where(o => o.Base is not null), o => o.Base!.Name, o => o.Base!.Region, BaseReady);

    private bool BaseReady(BaseOption o) =>
        Directory.Exists(Path.Combine(_basesRoot, o.Base!.FolderName))
        || TitleKey.IsValid(o.Base, _settings.TitleKeyFor(o.Base.TitleId));

    /// <summary>File name of the ROM.</summary>
    public string RomFileName => _detection is null ? "" : Path.GetFileName(_detection.Path);

    /// <summary>Game name from the database or ROM header.</summary>
    public string RomName => _detection?.Name ?? "";

    /// <summary>True when the ROM was found in the game database.</summary>
    public bool RomInDatabase => _detection?.InDatabase ?? false;

    /// <summary>Region in words.</summary>
    public string RomRegion => _detection?.Region switch { null => "", "USA" => "United States", var r => r };

    /// <summary>What to say when the ROM is not a known one.</summary>
    public string UnknownRomNote => IsSnes
        ? "Not one of the measured games: it runs with two controllers and nothing trimmed."
        : "Not in the game database. The header title is used and the default profile applies.";

    /// <summary>Number of players of a measured SNES game.</summary>
    public string RomPlayers => _detection?.Snes is { } game ? game.Players.ToString() : "Not known";

    /// <summary>How the SNES picture will look.</summary>
    public string RomPicture => _detection?.Snes?.Crop is { } crop && crop != new SnesCrop(0, 0, 0, 0)
        ? "4:3, with the black margins the game keeps during play trimmed"
        : "4:3";

    /// <summary>Save hardware in words.</summary>
    public string RomSave => !IsN64 ? "" : _detection?.Game?.Save switch
    {
        null => _detection is null ? "" : "Unknown, chosen automatically",
        SaveKind.None => "No save memory",
        SaveKind.Eeprom4K => "EEPROM 4 Kbit",
        SaveKind.Eeprom16K => "EEPROM 16 Kbit",
        SaveKind.Sram => "SRAM",
        SaveKind.Flash => "Flash RAM",
        _ => "",
    };

    /// <summary>Which controller accessory the emulator will plug in.</summary>
    public string RomControllers
    {
        get
        {
            if (_detection is null || !IsN64) return "";
            var p = _detection.Profile();
            var both = _detection.Game is { Rumble: true, MemPak: true };
            if (p.MemPack) return both ? "Controller Pak, where this game saves (one accessory at a time, so no Rumble)" : "Controller Pak";
            if (p.Rumble) return both ? "Rumble Pak (one accessory at a time, so no Controller Pak)" : "Rumble Pak";
            // With neither key in the ini the emulator still plugs a Rumble Pak.
            return _detection.Game is null ? "Rumble Pak, the emulator's default" : "Not used by this game";
        }
    }

    /// <summary>Whether the game runs with the Expansion Pak.</summary>
    public string RomExpansionPak => _detection is null || !IsN64 ? ""
        : _detection.Profile().ExpansionPak == false ? "Off: this game runs with 4 MB" : "On (8 MB)";

    /// <summary>The ini that will be written, read only.</summary>
    public string IniPreview => IsN64 ? _detection?.BuildIni(_communityIni) ?? "" : "";

    /// <summary>Detects a ROM of the console and fills the detection card.</summary>
    public void SetRom(string? path)
    {
        _detection = RomDetector.Detect(path, out var error, Console);
        RomError = _detection is null ? error ?? "Choose a ROM."
            : _detection.Compat is { IsBlocked: true } blocked
                ? blocked.Unplayable
                    ? "This game is not supported. The UWUVCI compatibility list says it runs but is not playable in Virtual Console."
                    : "This game is not supported yet. The UWUVCI compatibility list marks it as not working in Virtual Console."
                : null;
        Revalidate();
        // A folder the user picked stays; otherwise select the documented base for them.
        if (IsRomValid && !IsCustomBase && Recommended() is { } option) _ = ChooseBaseAsync(option);
        _communityIni = null;
        _ = FillIniAsync();
        _ = FillDetailsAsync();
    }

    // The community's ini of the game in the box, once it has been fetched; null when there is none or it cannot be reached.
    private string? _communityIni;

    private async Task FillIniAsync()
    {
        var detection = _detection;
        if (detection is null || !IsRomValid || !IsN64) return;
        string? ini = null;
        try
        {
            ini = await _service.FetchIniAsync(detection.GameCode, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception e)
        {
            // The ini is optional: nothing here may stop an inject.
            _log.LogWarning("Game ini fetch failed: {Type}", e.GetType().Name);
        }
        // Another ROM was chosen while this one was downloading.
        if (!ReferenceEquals(detection, _detection)) return;
        _communityIni = ini;
        OnPropertyChanged(nameof(IniPreview));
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

    // ---- Base ----

    /// <summary>Canonical path of the decrypted base, or empty.</summary>
    [ObservableProperty]
    private string _baseDir = "";

    /// <summary>Why the base was refused or the download failed.</summary>
    [ObservableProperty]
    private string? _baseError;

    /// <summary>The dropdown entries: a placeholder, then the known bases sorted by name and region.</summary>
    public IReadOnlyList<BaseOption> BaseOptions => _options;

    /// <summary>The dropdown selection. The placeholder when none or when a custom folder is used.</summary>
    [ObservableProperty]
    private BaseOption _selectedOption;

    /// <summary>The title key typed for the selected base. A secret: never logged.</summary>
    [ObservableProperty]
    private string _baseKeyInput = "";

    /// <summary>True while a download runs.</summary>
    [ObservableProperty]
    private bool _isDownloading;

    /// <summary>True when the base folder is usable.</summary>
    public bool IsBaseValid => BaseDir.Length > 0;

    /// <summary>True when the base step is satisfied.</summary>
    public bool IsBaseSatisfied => !NeedsBase || IsBaseValid;

    /// <summary>The selected known base, or null.</summary>
    public N64Base? SelectedBase => SelectedOption.Base;

    /// <summary>True when the ready base is a folder the user picked rather than a dropdown entry.</summary>
    public bool IsCustomBase => IsBaseValid && SelectedBase is null;

    private N64Base? Pending => SelectedBase is not null && !IsBaseValid && !IsDownloading ? SelectedBase : null;

    /// <summary>The saved key for the selected base when it still matches the hash, otherwise null.</summary>
    private string? SavedKey()
    {
        var b = SelectedBase;
        var key = b is null ? null : _settings.TitleKeyFor(b.TitleId);
        return b is not null && TitleKey.IsValid(b, key) ? key : null;
    }

    private string? TypedKey => SelectedBase is { } b && TitleKey.IsValid(b, BaseKeyInput.Trim()) ? BaseKeyInput.Trim() : null;

    /// <summary>True when the inline title key field should show: a base is chosen, not ready, and no key is saved.</summary>
    public bool ShowKeyField => Pending is not null && SavedKey() is null;

    /// <summary>True when the Download button should show.</summary>
    public bool ShowDownload => Pending is not null;

    /// <summary>"Try again" after a failed or cancelled download, otherwise "Download".</summary>
    public string DownloadButtonText => BaseError is null ? "Download" : "Try again";

    /// <summary>True when the selected base cannot download because the common key is missing.</summary>
    public bool ShowCommonKeyHint => Pending is not null && !HasCommonKey;

    /// <summary>Live validation of the typed title key, or null when empty or valid. Never repeats the input.</summary>
    public string? BaseKeyError
    {
        get
        {
            var typed = BaseKeyInput.Trim();
            if (typed.Length == 0 || SelectedBase is null || TypedKey is not null) return null;
            return InputGuard.IsHex(typed, 32)
                ? "This key does not match the selected base."
                : "The title key is 32 hexadecimal characters.";
        }
    }

    partial void OnSelectedOptionChanged(BaseOption value) => Revalidate();

    partial void OnBaseKeyInputChanged(string value)
    {
        Revalidate();
        // A key that matches the chosen base answers the only question left, so the download starts without another click.
        if (TypedKey is not null && DownloadSelectedBaseCommand.CanExecute(null)) _ = DownloadSelectedBaseCommand.ExecuteAsync(null);
    }

    partial void OnIsDownloadingChanged(bool value) => Revalidate();

    /// <summary>Checks a decrypted base folder (code, content, meta) the user picked. Resets the dropdown.</summary>
    public void SetBase(string? path)
    {
        SelectedOption = _options[0];
        BaseKeyInput = "";
        UseBase(path);
    }

    private void UseBase(string? path)
    {
        var r = InputGuard.CheckBaseFolder(path);
        BaseDir = r.Path ?? "";
        BaseError = r.Error;
        Revalidate();
    }

    /// <summary>
    /// Handles a pick in the dropdown: uses a copy already on disk, downloads when a matching key is saved,
    /// otherwise waits for the user to type the key.
    /// </summary>
    public async Task ChooseBaseAsync(BaseOption? option)
    {
        if (option is null || ReferenceEquals(option, SelectedOption) || IsDownloading) return;
        SelectedOption = option;
        BaseKeyInput = "";
        BaseDir = "";
        BaseError = null;
        Revalidate();
        if (option.Base is not { } b) return;

        var cached = Path.Combine(_basesRoot, b.FolderName);
        if (Directory.Exists(cached) && InputGuard.CheckBaseFolder(cached).IsValid)
        {
            UseBase(cached);
            return;
        }
        if (SavedKey() is { } key && HasCommonKey) await DownloadAsync(b, key).ConfigureAwait(true);
    }

    private bool CanDownloadSelected() =>
        Pending is not null && HasCommonKey && (SavedKey() ?? TypedKey) is not null;

    /// <summary>Downloads the selected base with the saved or typed key, saving a typed key first.</summary>
    [RelayCommand(CanExecute = nameof(CanDownloadSelected))]
    private async Task DownloadSelectedBaseAsync()
    {
        var b = SelectedBase!;
        var key = SavedKey();
        if (key is null)
        {
            key = TypedKey!;
            _settings.SaveTitleKey(b.TitleId, key);
            BaseKeyInput = "";
        }
        await DownloadAsync(b, key).ConfigureAwait(true);
    }

    private async Task DownloadAsync(N64Base b, string key)
    {
        var commonKey = _settings.ValidKeyOrEmpty;
        var final = Path.Combine(_basesRoot, b.FolderName);
        // Download beside the final folder and move it in only when complete, so a failed or
        // cancelled attempt is never mistaken for a ready base.
        var partial = final + ".partial";
        IsDownloading = true;
        BaseError = null;
        Percent = 0;
        ProgressMessage = "Starting download...";
        var cts = _cts = new CancellationTokenSource();
        try
        {
            _log.LogInformation("Downloading base {TitleId}", b.TitleId);
            if (Directory.Exists(partial)) Directory.Delete(partial, true);
            await _service.DownloadBaseAsync(b.TitleId.ToUpperInvariant(), key, commonKey, partial, NewProgress(), cts.Token)
                .ConfigureAwait(true);
            if (Directory.Exists(final)) Directory.Delete(final, true);
            Directory.Move(partial, final);
            UseBase(final);
            _log.LogInformation("Base {TitleId} ready", b.TitleId);
        }
        catch (OperationCanceledException)
        {
            BaseError = "Download cancelled.";
        }
        catch (Exception e)
        {
            BaseError = Describe(e, "download", key, commonKey);
        }
        finally
        {
            IsDownloading = false;
            cts.Dispose();
            _cts = null;
            TryDeleteDirectory(partial);
            Revalidate();
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best effort: the next download clears it first.
        }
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

    // ---- Options ----

    /// <summary>Stretch to 16:9.</summary>
    [ObservableProperty]
    private bool _wideScreen;

    /// <summary>Remove the dark filter overlay.</summary>
    [ObservableProperty]
    private bool _darkFilter;

    /// <summary>Internal render size of the Virtual Console engine.</summary>
    [ObservableProperty]
    private ResolutionChoice _resolutionChoice;

    /// <summary>Choices for the resolution control.</summary>
    public ResolutionChoice[] ResolutionChoices { get; } = Enum.GetValues<ResolutionChoice>();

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
        Phase == InjectPhase.Editing && IsRomValid && IsBaseSatisfied && IsDetailsValid
        && IsOutputValid && HasCommonKey && !IsDownloading;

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

    /// <summary>Cancels a running inject or download at the next step boundary.</summary>
    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    private void ClearRom()
    {
        _detection = null;
        _communityIni = null;
        RomError = null;
        GameName = "";
        ArtStatus = "";
        _autoName = null;
        _autoImages.Clear();
        foreach (var s in ImageSlots) s.Clear();
    }

    /// <summary>Clears the job for "Inject another". The console, base and output folder stay.</summary>
    public void Reset()
    {
        ClearRom();
        WideScreen = false;
        DarkFilter = false;
        ResolutionChoice = ResolutionChoice.Auto;
        ResultPath = null;
        ErrorMessage = null;
        Percent = 0;
        ProgressMessage = "";
        Phase = InjectPhase.Editing;
        Revalidate();
    }

    internal InjectRequest BuildRequest() => new(Console, _detection!.Path, NeedsBase ? BaseDir : "", GameName.Trim())
    {
        N64 = new N64Options
        {
            CommunityIni = _communityIni,
            WideScreen = WideScreen,
            DarkFilter = DarkFilter,
            Canvas = ResolutionChoice switch { ResolutionChoice.Original => UWUVCI.Core.N64.N64Profiles.StandardCanvas, ResolutionChoice.Sharp => UWUVCI.Core.N64.N64Profiles.SharpCanvas, _ => null },
        },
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
            nameof(Detection), nameof(IsRomValid), nameof(HasRom), nameof(CompatSummary), nameof(RomFileName), nameof(RomName),
            nameof(RomInDatabase), nameof(RomRegion), nameof(RomSave), nameof(RomControllers),
            nameof(RomExpansionPak), nameof(IniPreview), nameof(Console), nameof(IsN64), nameof(IsSnes), nameof(NeedsBase), nameof(RomHint),
            nameof(UnknownRomNote), nameof(RomPlayers), nameof(RomPicture), nameof(IsBaseValid), nameof(IsBaseSatisfied), nameof(GameNameError),
            nameof(IsDetailsValid), nameof(OutputError), nameof(IsOutputValid),
            nameof(HasCommonKey), nameof(CanInject), nameof(SelectedBase), nameof(IsCustomBase), nameof(ShowKeyField),
            nameof(ShowDownload), nameof(DownloadButtonText), nameof(ShowCommonKeyHint), nameof(BaseKeyError),
        })
            OnPropertyChanged(n);
        InjectCommand.NotifyCanExecuteChanged();
        DownloadSelectedBaseCommand.NotifyCanExecuteChanged();
    }
}
