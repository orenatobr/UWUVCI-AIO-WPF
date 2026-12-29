# Installs the latest UWUVCI release for Windows into %LOCALAPPDATA%\Programs\UWUVCI and adds a Start menu
# shortcut. The zip is checked against its published SHA-256 first. Files already there are overwritten, never removed.
#
#   irm https://raw.githubusercontent.com/orenatobr/UWUVCI-AIO-WPF/main/windows/install.ps1 | iex
#
# Environment (optional): UWUVCI_DEST overrides the install folder.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'   # the progress bar makes Windows PowerShell downloads very slow
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $dest = if ($env:UWUVCI_DEST) { $env:UWUVCI_DEST } else { Join-Path $env:LOCALAPPDATA 'Programs\UWUVCI' }
    $release = Invoke-RestMethod 'https://api.github.com/repos/orenatobr/UWUVCI-AIO-WPF/releases/latest' -Headers @{ 'User-Agent' = 'uwuvci-install' }
    $zip = $release.assets | Where-Object { $_.name -like 'UWUVCI-Windows-*.zip' }
    $sum = $release.assets | Where-Object { $_.name -like 'UWUVCI-Windows-*.zip.sha256' }
    if (-not $zip -or -not $sum) { throw "Release $($release.tag_name) has no Windows build." }

    $tmp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
    New-Item -ItemType Directory -Path $tmp | Out-Null
    try {
        Write-Host "Downloading $($zip.name) ..."
        $file = Join-Path $tmp $zip.name
        Invoke-WebRequest $zip.browser_download_url -OutFile $file -UseBasicParsing
        Invoke-WebRequest $sum.browser_download_url -OutFile "$file.sha256" -UseBasicParsing

        $expected = ((Get-Content "$file.sha256" -Raw) -split '\s+')[0]
        $actual = (Get-FileHash $file -Algorithm SHA256).Hash
        if ($expected -ne $actual) { throw "SHA-256 mismatch, aborting. Expected $expected, got $actual." }

        New-Item -ItemType Directory -Force -Path $dest | Out-Null
        Expand-Archive -Path $file -DestinationPath $dest -Force
    }
    finally {
        Remove-Item $tmp -Recurse -Force
    }

    $exe = Join-Path $dest 'UWUVCI AIO WPF.exe'
    if (-not (Test-Path $exe)) { throw "UWUVCI AIO WPF.exe was not found in the download." }

    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'UWUVCI AIO.lnk'))
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $dest
    $shortcut.Save()

    Write-Host "Installed: $exe"
}
