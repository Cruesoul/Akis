param([string]$OutputPath = 'Akis.exe')
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$files = @(Get-ChildItem -Path 'src\*.cs' | ForEach-Object FullName)
& $compiler /nologo /target:winexe /optimize+ /utf8output /codepage:65001 /win32icon:opera/icons/app.ico "/out:$OutputPath" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll $files
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
