# Gives every installer build a new version while preserving the surrounding files.
param(
    [string] $Root = (Split-Path $PSScriptRoot -Parent),
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version
)
$ErrorActionPreference = 'Stop'
$projectPath = Join-Path $Root 'ClipSpeak\ClipSpeak.csproj'
$installerPath = Join-Path $Root 'installer\ClipSpeak.iss'
$readmePath = Join-Path $Root 'README.md'
$project = [System.IO.File]::ReadAllText($projectPath)
$installer = [System.IO.File]::ReadAllText($installerPath)
$readme = [System.IO.File]::ReadAllText($readmePath)
$match = [regex]::Match($project, '<Version>(\d+)\.(\d+)\.(\d+)</Version>')
if (!$match.Success) { throw 'Could not find the application version.' }
$current = $match.Groups[1].Value + '.' + $match.Groups[2].Value + '.' + $match.Groups[3].Value
$next = $match.Groups[1].Value + '.' + ([int]$match.Groups[2].Value + 1) + '.0'
if ($Version) { $next = $Version }
$currentAssembly = [regex]::Escape($current + '.0')
$currentVersion = [regex]::Escape($current)
$patterns = @(
    @($project, "<Version>$currentVersion</Version>"),
    @($project, "<FileVersion>$currentAssembly</FileVersion>"),
    @($project, "<AssemblyVersion>$currentAssembly</AssemblyVersion>"),
    @($installer, "#define MyAppVersion `"$currentVersion`""),
    @($readme, 'Current version: `' + $currentVersion + '`')
)
foreach ($entry in $patterns) {
    if ([regex]::Matches($entry[0], $entry[1]).Count -ne 1) {
        throw 'Version surfaces are inconsistent. No version files were changed.'
    }
}
$project = $project.Replace("<Version>$current</Version>", "<Version>$next</Version>")
$project = $project.Replace("<FileVersion>$current.0</FileVersion>", "<FileVersion>$next.0</FileVersion>")
$project = $project.Replace("<AssemblyVersion>$current.0</AssemblyVersion>", "<AssemblyVersion>$next.0</AssemblyVersion>")
$installer = $installer.Replace("#define MyAppVersion `"$current`"", "#define MyAppVersion `"$next`"")
$readme = $readme.Replace(('Current version: `' + $current + '`'), ('Current version: `' + $next + '`'))
$encoding = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($projectPath, $project, $encoding)
[System.IO.File]::WriteAllText($installerPath, $installer, $encoding)
[System.IO.File]::WriteAllText($readmePath, $readme, $encoding)
Write-Host "Installer version: $current -> $next"
