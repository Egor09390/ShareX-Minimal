param(
    [Parameter(Mandatory)]
    [string]$StagingDirectory,

    [Parameter(Mandatory)]
    [string]$Archive
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$profile = Join-Path $PSScriptRoot 'MinimalPortable'
$StagingDirectory = [IO.Path]::GetFullPath($StagingDirectory)
$Archive = [IO.Path]::GetFullPath($Archive)

if ((Test-Path -LiteralPath $StagingDirectory) -or (Test-Path -LiteralPath $Archive)) {
    throw 'Choose a new staging directory and ZIP path.'
}

dotnet publish (Join-Path $repo 'ShareX/ShareX.csproj') -c Release -p:Platform=x64 --self-contained true -p:PublishReadyToRun=false -o $StagingDirectory
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$configDirectory = Join-Path $StagingDirectory 'ShareX'
New-Item -ItemType Directory -Path $configDirectory | Out-Null
Copy-Item -LiteralPath (Join-Path $profile 'ApplicationConfig.json'), (Join-Path $profile 'HotkeysConfig.json') -Destination $configDirectory
Copy-Item -LiteralPath (Join-Path $profile 'README.ru.txt'), (Join-Path $repo 'LICENSE.txt'), (Join-Path $repo 'Licenses') -Destination $StagingDirectory -Recurse
New-Item -ItemType File -Path (Join-Path $StagingDirectory 'Portable'), (Join-Path $StagingDirectory 'Minimal') | Out-Null

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($StagingDirectory, $Archive, 'Optimal', $false)
