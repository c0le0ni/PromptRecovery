# Builds the release PromptRecovery.exe and puts it on the website.
#
#   .\publish.ps1            -> release\PromptRecovery.exe and site\download\PromptRecovery.exe
#
# The .exe is self-contained (it carries .NET inside), so people only download and double-click it.
# Opened from Downloads, it installs itself for the current user (see Install.cs).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o release
if ($LASTEXITCODE) { throw "dotnet publish failed" }

# Logic tests, run on the exact .exe that ships (exit code = number of failures).
$t = Start-Process release\PromptRecovery.exe -ArgumentList '--selftest', "$PWD\release\selftest.txt" -Wait -PassThru
if ($t.ExitCode) { Get-Content release\selftest.txt; throw "$($t.ExitCode) test(s) failed" }

New-Item -ItemType Directory -Force site\download | Out-Null
Copy-Item release\PromptRecovery.exe site\download\PromptRecovery.exe -Force
$exe = Get-Item site\download\PromptRecovery.exe
$version = (Get-Item release\PromptRecovery.exe).VersionInfo.ProductVersion -replace '\+.*$', ''
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
# site\download\latest.json tells the page which version and size it is serving.
$json = @{ version = $version; size = $exe.Length; sha256 = $hash } | ConvertTo-Json
[IO.File]::WriteAllText("$PWD\site\download\latest.json", $json)   # UTF-8 without BOM
"PromptRecovery $version  $([math]::Round($exe.Length / 1MB, 1)) MB  sha256 $hash"

