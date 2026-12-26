# Joins the repository's verified Signalbot model parts for offline packaging.
$ErrorActionPreference = 'Stop'
function Get-Sha256([string] $path) {
    $stream = [System.IO.File]::OpenRead($path)
    $hash = [System.Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
    finally { $hash.Dispose(); $stream.Dispose() }
}
$root = Split-Path $PSScriptRoot -Parent
$partsDirectory = Join-Path $root 'ClipSpeak\IvritAi\model'
$manifest = Get-Content -LiteralPath (Join-Path $partsDirectory 'parts.json') -Raw | ConvertFrom-Json
$expectedName = 'ivrit-large-v3-turbo-q8_0.bin'
$expectedHash = '123a936e686b06d45b52dc1790251a1418841352ca94079ae643d57893ffc9a6'
if ($manifest.name -ne $expectedName -or $manifest.sha256 -ne $expectedHash -or $manifest.size -ne 874188075) {
    throw 'The bundled ivrit.ai model manifest does not match the pinned Signalbot model.'
}
$assets = Join-Path $root 'ClipSpeak\Whisper'
New-Item -ItemType Directory -Force $assets | Out-Null
$model = Join-Path $assets $expectedName
if ((Test-Path -LiteralPath $model) -and (Get-Item -LiteralPath $model).Length -eq $manifest.size -and
    (Get-Sha256 $model) -eq $expectedHash) {
    Write-Host 'Verified bundled ivrit.ai Hebrew model is ready for offline packaging.'
    return
}
$temporary = "$model.assembling"
try {
    $output = [System.IO.File]::Create($temporary)
    try {
        foreach ($part in $manifest.parts) {
            if ([System.IO.Path]::GetFileName($part.name) -ne $part.name) { throw 'Invalid ivrit.ai model part name.' }
            $path = Join-Path $partsDirectory $part.name
            if (!(Test-Path -LiteralPath $path) -or (Get-Item -LiteralPath $path).Length -ne $part.size -or
                (Get-Sha256 $path) -ne $part.sha256) {
                throw "Bundled ivrit.ai model part is missing or corrupt: $($part.name)"
            }
            $inputStream = [System.IO.File]::OpenRead($path)
            try { $inputStream.CopyTo($output) }
            finally { $inputStream.Dispose() }
        }
    }
    finally { $output.Dispose() }
    if ((Get-Item -LiteralPath $temporary).Length -ne $manifest.size -or
        (Get-Sha256 $temporary) -ne $expectedHash) {
        throw 'Joined ivrit.ai Hebrew model checksum mismatch.'
    }
    Move-Item -LiteralPath $temporary -Destination $model -Force
}
finally {
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
}
Write-Host 'Verified and joined bundled ivrit.ai Hebrew model for offline packaging.'
