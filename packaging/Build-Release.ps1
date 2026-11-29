param([string]$OutputDirectory=(Join-Path $PSScriptRoot '..\work\release-output'),
      [string]$VisualStudioRoot=$env:WEIMIRROR_VS_ROOT,
      [string]$Dependencies=(Join-Path $PSScriptRoot '..\work\deps'),
      [string]$InnoCompiler)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$Dependencies=[IO.Path]::GetFullPath($Dependencies)
$output=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($output) | Out-Null
& (Join-Path $PSScriptRoot 'Restore-Dependencies.ps1') -Destination $Dependencies -IncludeInstaller
if(!$InnoCompiler) {$InnoCompiler=Join-Path $Dependencies 'inno\ISCC.exe'}
if(!(Test-Path -LiteralPath $InnoCompiler)) {
    $setup=Join-Path $Dependencies 'inno-setup.exe'
    if((Get-AuthenticodeSignature -LiteralPath $setup).Status -ne 'Valid') {throw 'Inno Setup signature is not valid.'}
    $process=Start-Process -FilePath $setup -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/CURRENTUSER','/NOICONS',('/DIR='+ (Join-Path $Dependencies 'inno')) -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0) {throw 'Could not prepare the Inno compiler.'}
}
$bootstrapper=Join-Path $Dependencies 'MicrosoftEdgeWebview2Setup.exe'
if(!(Test-Path -LiteralPath $bootstrapper)) {Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrapper -TimeoutSec 180}
$signature=Get-AuthenticodeSignature -LiteralPath $bootstrapper
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation') {throw 'The WebView2 runtime bootstrapper is not signed by Microsoft.'}
$layout=Join-Path $project 'work\release-layout'
& (Join-Path $project 'build.ps1') -OutputDirectory $layout -Architecture @('x64','x86','arm') -VisualStudioRoot $VisualStudioRoot -Dependencies $Dependencies
foreach($arch in @('x64','x86','arm')) {
    $source=Join-Path $layout $arch
    $licenses=Join-Path $source 'licenses'
    [IO.Directory]::CreateDirectory($licenses) | Out-Null
    Copy-Item -LiteralPath (Join-Path $Dependencies 'webview2\LICENSE.txt') -Destination (Join-Path $licenses 'WebView2-LICENSE.txt') -Force
    Copy-Item -LiteralPath (Join-Path $Dependencies 'webview2\NOTICE.txt') -Destination (Join-Path $licenses 'WebView2-NOTICE.txt') -Force
    Copy-Item -LiteralPath (Join-Path $project 'ui\vendor\material\LICENSE') -Destination (Join-Path $licenses 'Material-Color-Utilities-LICENSE.txt') -Force
    Copy-Item -LiteralPath (Join-Path $project 'native\LICENSE') -Destination (Join-Path $licenses 'Apple-Core-GPL-3.0.txt') -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Third-Party-Sources.txt') -Destination $licenses -Force
    Copy-Item -LiteralPath $bootstrapper -Destination $source -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Portable-Readme.txt') -Destination (Join-Path $source 'README.txt') -Force
    & $InnoCompiler (Join-Path $PSScriptRoot 'WeiMirror.iss') "/DSourceRoot=$source" "/DPackageArch=$arch" "/DOutputRoot=$output"
    if($LASTEXITCODE) {throw "Inno build failed for $arch"}
    [IO.File]::WriteAllText((Join-Path $source 'portable.flag'),'WeiMirror portable data stays in the data subfolder.')
    $zip=Join-Path $output "WeiMirror_portable_$arch.zip"
    if(Test-Path -LiteralPath $zip) {Remove-Item -LiteralPath $zip -Force}
    Compress-Archive -Path (Join-Path $source '*') -DestinationPath $zip -CompressionLevel Optimal
}
Copy-Item -LiteralPath (Join-Path $layout 'WeiMirror.Source.zip') -Destination $output -Force
Copy-Item -LiteralPath (Join-Path $project 'branding\WeiMirror.png'),(Join-Path $project 'branding\WeiMirror.svg') -Destination $output -Force
Get-ChildItem -LiteralPath $output -File | Where-Object Name -ne 'SHA256SUMS.txt' | Get-FileHash -Algorithm SHA256 | ForEach-Object {$_.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_.Path)} | Set-Content -Encoding utf8 (Join-Path $output 'SHA256SUMS.txt')
Write-Output "Release artifacts: $output"
