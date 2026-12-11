[CmdletBinding()]
param(
    [string]$Preset = "Windows Desktop",
    [string]$ExportFileName = "Rhythia.exe",
    [string]$ArchiveName = "windows.zip"
)

$ErrorActionPreference = "Stop"
$projectRoot = $PSScriptRoot
$Preset = $Preset.Trim()
$ExportFileName = $ExportFileName.Trim()
$ArchiveName = $ArchiveName.Trim()
$presetFile = Join-Path $projectRoot "export_presets.cfg"
$projectFile = Join-Path $projectRoot "project.godot"
$projectConfig = Get-Content -LiteralPath $projectFile -Raw
$projectNameMatch = [Regex]::Match($projectConfig, '(?m)^config/name="([^"]+)"$')
$projectVersionMatch = [Regex]::Match($projectConfig, '(?m)^config/version="([^"]+)"$')

if (-not $projectNameMatch.Success) {
    throw "Could not read config/name from project.godot."
}
if (-not $projectVersionMatch.Success) {
    throw "Could not read config/version from project.godot."
}

$projectName = $projectNameMatch.Groups[1].Value
$projectVersion = $projectVersionMatch.Groups[1].Value
$versionNumberMatch = [Regex]::Match($projectVersion, '(?<!\d)(\d+\.\d+\.\d+(?:\.\d+)?)(?!\d)')
if (-not $versionNumberMatch.Success) {
    throw "Could not find a numeric version in project.godot config/version '$projectVersion'."
}

$productVersion = $versionNumberMatch.Groups[1].Value
if (($productVersion.Split('.')).Count -eq 3) {
    $productVersion += ".0"
}

if (-not (Test-Path -LiteralPath $presetFile -PathType Leaf)) {
    throw "Missing export_presets.cfg. Create an export preset named '$Preset' in the Godot editor first."
}

$presetContents = Get-Content -LiteralPath $presetFile -Raw
if ($presetContents -notmatch ('(?im)^name="' + [Regex]::Escape($Preset) + '"$')) {
    throw "Export preset '$Preset' was not found in export_presets.cfg."
}

$GodotExecutable = Join-Path $projectRoot ".godot-sdk\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
if (-not (Test-Path -LiteralPath $GodotExecutable -PathType Leaf)) {
    throw "Project-bundled Godot .NET executable not found: $GodotExecutable"
}

if ($Preset -eq "Windows Desktop") {
    $templateDirectory = Join-Path $env:APPDATA "Godot\export_templates\4.7.2.stable.mono"
    $requiredTemplates = @("windows_debug_x86_64.exe", "windows_release_x86_64.exe")
    $missingTemplates = @($requiredTemplates | Where-Object {
        -not (Test-Path -LiteralPath (Join-Path $templateDirectory $_) -PathType Leaf)
    })
    if ($missingTemplates.Count -gt 0) {
        throw "Windows export templates are missing from '$templateDirectory': $($missingTemplates -join ', '). Install the Godot 4.7.2 .NET export templates from the bundled editor's Project > Export > Manage Export Templates, then rerun this script."
    }
}

if ([IO.Path]::IsPathRooted($ArchiveName) -or [IO.Path]::GetFileName($ArchiveName) -ne $ArchiveName) {
    throw "ArchiveName must be a file name, not a path."
}
if ([IO.Path]::IsPathRooted($ExportFileName) -or [IO.Path]::GetFileName($ExportFileName) -ne $ExportFileName) {
    throw "ExportFileName must be a file name, not a path."
}

$outputDirectory = Join-Path $projectRoot "build\packages"
$archivePath = Join-Path $outputDirectory $ArchiveName
$stageDirectory = Join-Path $outputDirectory (".package-" + [Guid]::NewGuid().ToString("N"))
$exportPath = Join-Path $stageDirectory $ExportFileName
$projectFilesToPreserve = @{}
foreach ($fileName in @("project.godot", "packages.lock.json")) {
    $filePath = Join-Path $projectRoot $fileName
    if (Test-Path -LiteralPath $filePath -PathType Leaf) {
        $projectFilesToPreserve[$filePath] = [IO.File]::ReadAllBytes($filePath)
    }
}
$projectFilesToPreserve[$presetFile] = [IO.File]::ReadAllBytes($presetFile)
$bundledDotnetDirectory = Join-Path $projectRoot ".dotnet"
$previousDotnetRoot = $env:DOTNET_ROOT
$previousPath = $env:PATH
if (Test-Path -LiteralPath (Join-Path $bundledDotnetDirectory "dotnet.exe") -PathType Leaf) {
    $env:DOTNET_ROOT = $bundledDotnetDirectory
    $env:PATH = "$bundledDotnetDirectory;$previousPath"
}

function Invoke-Godot {
    param([string[]]$Arguments, [string]$Action)

    $quotedArguments = $Arguments | ForEach-Object { '"' + $_.Replace('"', '\"') + '"' }
    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $GodotExecutable
    $startInfo.Arguments = $quotedArguments -join " "
    $startInfo.WorkingDirectory = $projectRoot
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $process = New-Object System.Diagnostics.Process
    $process.StartInfo = $startInfo
    $process.Start() | Out-Null
    $standardOutput = $process.StandardOutput.ReadToEndAsync()
    $standardError = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    if ($standardOutput.Result) {
        [Console]::Out.Write($standardOutput.Result)
    }
    if ($standardError.Result) {
        [Console]::Error.Write($standardError.Result)
    }
    if ($process.ExitCode -ne 0) {
        throw "Godot failed to $Action (exit code $($process.ExitCode))."
    }
}

function Set-PresetSetting {
    param(
        [string]$Contents,
        [string]$PresetId,
        [string]$SectionSuffix,
        [string]$Setting,
        [string]$Value
    )

    $sectionPattern = '(?s)(^\[preset\.' + [Regex]::Escape($PresetId) + [Regex]::Escape($SectionSuffix) + '\]\r?\n)(.*?)(?=^\[|\z)'
    $sectionMatch = [Regex]::Match($Contents, $sectionPattern, [System.Text.RegularExpressions.RegexOptions]::Multiline)
    if (-not $sectionMatch.Success) {
        throw "Export settings section for preset '$Preset' was not found."
    }

    $settingPattern = '(?m)^' + [Regex]::Escape($Setting) + '=[^\r\n]*'
    if (-not [Regex]::IsMatch($sectionMatch.Groups[2].Value, $settingPattern)) {
        throw "Export setting '$Setting' is missing from preset '$Preset'."
    }

    $escapedValue = $Value.Replace('\', '\\').Replace('"', '\"')
    $replacement = "$Setting=`"$escapedValue`""
    $evaluator = [System.Text.RegularExpressions.MatchEvaluator]{
        param($match)
        return $replacement
    }
    $updatedOptions = [Regex]::Replace($sectionMatch.Groups[2].Value, $settingPattern, $evaluator, 1)

    return $Contents.Substring(0, $sectionMatch.Groups[2].Index) +
        $updatedOptions +
        $Contents.Substring($sectionMatch.Groups[2].Index + $sectionMatch.Groups[2].Length)
}

try {
    New-Item -ItemType Directory -Path $stageDirectory -Force | Out-Null
    if ($Preset -eq "Windows Desktop") {
        $iconGenerator = Join-Path $projectRoot "Regenerate Icon.ps1"
        if (-not (Test-Path -LiteralPath $iconGenerator -PathType Leaf)) {
            throw "Logo icon generator not found: $iconGenerator"
        }

        & $iconGenerator
        $iconPath = Join-Path $projectRoot "textures\icon.ico"
        if (-not (Test-Path -LiteralPath $iconPath -PathType Leaf)) {
            throw "Logo icon was not generated: $iconPath"
        }

        $presetHeaders = [Regex]::Matches($presetContents, '(?m)^\[preset\.(\d+)\]\r?$')
        $presetId = $null
        foreach ($header in $presetHeaders) {
            $sectionStart = $header.Index + $header.Length
            $remainingContents = $presetContents.Substring($sectionStart)
            $nextHeader = [Regex]::Match($remainingContents, '(?m)^\[')
            $sectionLength = if ($nextHeader.Success) { $nextHeader.Index } else { $remainingContents.Length }
            $section = $remainingContents.Substring(0, $sectionLength)
            $nameMatch = [Regex]::Match($section, '(?m)^name="([^"]+)"$')
            if ($nameMatch.Success -and $nameMatch.Groups[1].Value -eq $Preset) {
                $presetId = $header.Groups[1].Value
                break
            }
        }

        if ($null -eq $presetId) {
            throw "Export preset '$Preset' was not found."
        }

        $presetContents = Set-PresetSetting -Contents $presetContents -PresetId $presetId -SectionSuffix "" -Setting "exclude_filter" -Value "build/*"
        $presetContents = Set-PresetSetting -Contents $presetContents -PresetId $presetId -SectionSuffix ".options" -Setting "application/icon" -Value "res://textures/icon.ico"
        $presetContents = Set-PresetSetting -Contents $presetContents -PresetId $presetId -SectionSuffix ".options" -Setting "application/file_version" -Value $productVersion
        $presetContents = Set-PresetSetting -Contents $presetContents -PresetId $presetId -SectionSuffix ".options" -Setting "application/product_version" -Value $productVersion
        $presetContents = Set-PresetSetting -Contents $presetContents -PresetId $presetId -SectionSuffix ".options" -Setting "application/product_name" -Value $projectName
        [IO.File]::WriteAllText($presetFile, $presetContents, [System.Text.UTF8Encoding]::new($false))
    }

    Write-Output "Building $projectName version $projectVersion."
    Invoke-Godot -Arguments @("--headless", "--path", $projectRoot, "--editor", "--build-solutions", "--quit") -Action "build the C# solution"
    Invoke-Godot -Arguments @("--headless", "--path", $projectRoot, "--export-release", $Preset, $exportPath) -Action "export preset '$Preset'"
    if (-not (Test-Path -LiteralPath $exportPath -PathType Leaf)) {
        throw "Godot completed the export but did not create '$exportPath'."
    }

    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    $stageContents = Get-ChildItem -LiteralPath $stageDirectory -Force
    Compress-Archive -Path $stageContents.FullName -DestinationPath $archivePath -Force
    Write-Output "Packaged game: $archivePath"
}
finally {
    try {
        foreach ($filePath in $projectFilesToPreserve.Keys) {
            [IO.File]::WriteAllBytes($filePath, $projectFilesToPreserve[$filePath])
        }
    } finally {
        if (Test-Path -LiteralPath $stageDirectory) {
            Remove-Item -LiteralPath $stageDirectory -Recurse -Force
        }
        $env:DOTNET_ROOT = $previousDotnetRoot
        $env:PATH = $previousPath
    }
}
