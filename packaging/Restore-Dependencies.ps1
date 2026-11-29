param([string]$Destination=(Join-Path $PSScriptRoot '..\work\deps'),[switch]$IncludeInstaller)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$Destination=[IO.Path]::GetFullPath($Destination)
[IO.Directory]::CreateDirectory($Destination) | Out-Null
$assets=@(
    @('scrcpy-x64.zip','https://github.com/Genymobile/scrcpy/releases/download/v5.0.1/scrcpy-win64-v5.0.1.zip','b12a2c4ee8be317422451fc7dcf8ee20a71b5ea7ef9ad73ddd825a25316227a5'),
    @('scrcpy-x86.zip','https://github.com/Genymobile/scrcpy/releases/download/v5.0.1/scrcpy-win32-v5.0.1.zip','0cb65ebf1bce892fa4d1502d699af0c7a1a7f24d7febcb9ef72894e3f23fc2ad'),
    @('scrcpy-arm64.zip','https://github.com/Genymobile/scrcpy/releases/download/v5.0.1/scrcpy-winarm64-v5.0.1.zip','16c3fc2068df64946f670e3504b4752073ebae47a416a45b46e79a5ab19c689b'),
    @('webview2.nupkg','https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4370.26/microsoft.web.webview2.1.0.4370.26.nupkg','1c0dacac84b70109b3fd42f90c53a0ba942abc3a87590d7a4e0ccd86e4a06cf4'),
    @('7zr.exe','https://github.com/ip7z/7zip/releases/download/26.06/7zr.exe','e80db2dad715a6c5adabe292d31ed54e11f4e9b99ca349827b50573b175891bc'),
    @('iPhoneMirror-v1.8.3-win-x64.zip','https://github.com/RayrenSX/iPhoneMirror/releases/download/v1.8.3/iPhoneMirror-v1.8.3-win-x64.zip','97c5ded39a9437069cb24fd4ee59fe9775c1ebcf2700e3fd6305c9e424396bf0')
)
if($IncludeInstaller) { $assets+=,@('inno-setup.exe','https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe','8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0') }
foreach($asset in $assets) {
    $path=Join-Path $Destination $asset[0]
    if(!(Test-Path -LiteralPath $path)) {
        $timeout=if($asset[0] -eq 'iPhoneMirror-v1.8.3-win-x64.zip'){1800}else{180}
        $partial=$path+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
        try {
            Invoke-WebRequest -Uri $asset[1] -OutFile $partial -TimeoutSec $timeout
            if((Get-FileHash -LiteralPath $partial).Hash -ne $asset[2]) { throw "Dependency hash mismatch: $($asset[0])" }
            [IO.File]::Move($partial,$path)
        } finally {
            if(Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
        }
    }
    if((Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() -ne $asset[2]) { throw "Dependency hash mismatch: $($asset[0])" }
}
foreach($arch in @('x64','x86','arm64')) {
    $target=Join-Path $Destination "scrcpy-$arch"
    if(!(Test-Path -LiteralPath $target)) { Expand-Archive -LiteralPath (Join-Path $Destination "scrcpy-$arch.zip") -DestinationPath $target }
}
if(!(Test-Path -LiteralPath (Join-Path $Destination 'webview2'))) {
    [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $Destination 'webview2.nupkg'),(Join-Path $Destination 'webview2'))
}
Write-Output 'Official dependencies verified.'
