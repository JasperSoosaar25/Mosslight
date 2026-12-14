[CmdletBinding()]
param(
    [ValidateSet('x64','ARM64')][string[]]$Platform = @('x64','ARM64'),
    [switch]$VerifyUI
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Push-Location -LiteralPath $root
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $artifacts = Join-Path $root 'artifacts'
    $checksums = @()
    foreach ($arch in $Platform) {
        $rid = 'win-' + $arch.ToLowerInvariant()
        $name = "Mosslight-$rid"
        $folder = Join-Path $artifacts $name
        $exe = Join-Path $folder 'Mosslight.exe'
        $zip = "$folder.zip"
        # Always publish to a clean directory. Keep an existing build until its replacement is ready.
        $staging = Join-Path $artifacts ('stage-' + [Guid]::NewGuid().ToString('N'))
        dotnet publish src/Mosslight/Mosslight.csproj -c Release "-p:Platform=$arch" -r $rid --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $staging
        if ($LASTEXITCODE) { throw "Publish failed for $rid" }
        foreach ($file in 'Mosslight.exe','Mosslight.pri','App.xbf','Microsoft.UI.Xaml.dll','coreclr.dll','Assets\Moonrise.png','Assets\Mosslight.ico') {
            if (!(Test-Path -LiteralPath (Join-Path $staging $file))) { throw "$rid is missing $file" }
        }
        $bytes = [IO.File]::ReadAllBytes((Join-Path $staging 'Mosslight.exe'))
        $machine = [BitConverter]::ToUInt16($bytes, [BitConverter]::ToInt32($bytes, 60) + 4)
        if (($arch -eq 'x64' -and $machine -ne 34404) -or ($arch -eq 'ARM64' -and $machine -ne 43620)) {
            throw "Invalid architecture in $rid"
        }
        if ($VerifyUI -and $arch -eq 'x64') {
            $process = Start-Process -FilePath (Join-Path $staging 'Mosslight.exe') -ArgumentList '--verify-ui' -PassThru -WindowStyle Hidden -WorkingDirectory $root
            if (!$process.WaitForExit(60000)) { throw 'UI check timed out.' }
            $log = Get-Content -LiteralPath (Join-Path $artifacts 'verification\result.txt')
            $log
            if ($process.ExitCode -ne 0 -or $log[-1] -ne 'PASS') { throw 'UI check failed.' }
        }
        if (Test-Path -LiteralPath $folder) {
            $old = (Resolve-Path -LiteralPath $folder).Path
            if ([IO.Path]::GetDirectoryName($old) -ne $artifacts) { throw 'Unexpected output path.' }
            Move-Item -LiteralPath $old -Destination (Join-Path $artifacts ('previous-' + [Guid]::NewGuid().ToString('N')))
        }
        Move-Item -LiteralPath $staging -Destination $folder
        if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
        [IO.Compression.ZipFile]::CreateFromDirectory($folder,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
        $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        $checksums += "$hash  $name.zip"
        Write-Output $exe
    }
    Set-Content -LiteralPath (Join-Path $artifacts 'SHA256SUMS.txt') -Value $checksums -Encoding Ascii
    $checksums
} finally {
    Pop-Location
}
