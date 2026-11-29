# Build the multi-architecture Studio and its isolated x64 Apple worker.
param([string]$OutputDirectory=(Join-Path $PSScriptRoot 'bin'),
      [string]$VisualStudioRoot=$env:WEIMIRROR_VS_ROOT,
      [ValidateSet('x64','x86','arm')][string[]]$Architecture=@('x64'),
      [string]$Dependencies=(Join-Path $PSScriptRoot 'work\deps'))
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$outDir=[IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($outDir) | Out-Null
$sevenZip=Join-Path $Dependencies '7zr.exe'
if(!(Test-Path (Join-Path $Dependencies 'webview2\lib\net462\Microsoft.Web.WebView2.Core.dll')) -or !(Test-Path -LiteralPath $sevenZip)) {
    & (Join-Path $root 'packaging\Restore-Dependencies.ps1') -Destination $Dependencies
}
if((Get-FileHash -LiteralPath $sevenZip).Hash -ne 'e80db2dad715a6c5adabe292d31ed54e11f4e9b99ca349827b50573b175891bc') {
    throw 'Dependency hash mismatch: 7zr.exe'
}
& (Join-Path $root 'native\build.ps1') -VisualStudioRoot $VisualStudioRoot -OutputDirectory (Join-Path $root 'work\native-build') | Out-Host
$nativeCore=Join-Path $root 'work\native-build\src\Core\iPhoneMirror.Core.dll'
if(!(Test-Path -LiteralPath $nativeCore)) { throw 'Native audio core is missing.' }
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
Add-Type -Path (Join-Path $PSHOME 'Microsoft.CodeAnalysis.dll')
Add-Type -Path (Join-Path $PSHOME 'Microsoft.CodeAnalysis.CSharp.dll')
$sdk=Join-Path $Dependencies 'webview2\lib\net462'
$files=@(Get-ChildItem -LiteralPath $root -File -Force | Sort-Object Name)
$support=@(foreach($folder in @('tests','native','ui','branding','packaging','docs','.github')) { Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Recurse -Force | Sort-Object FullName })
$archive=Join-Path $outDir 'WeiMirror.Source.zip'
$stream=[IO.File]::Create($archive)
try {
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
    try {
        foreach($file in ($files+$support)) {
            $relative=[IO.Path]::GetRelativePath($root,$file.FullName).Replace('\','/')
            $entry=$zip.CreateEntry($relative,[IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $input=$file.OpenRead();$output=$entry.Open()
            try {$input.CopyTo($output)} finally {$input.Dispose();$output.Dispose()}
        }
    } finally {$zip.Dispose()}
} finally {$stream.Dispose()}
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@($files | Where-Object Extension -eq '.cs' | ForEach-Object { [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($_.FullName)) })
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@(
    @('mscorlib','System','System.Core','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem','System.Net.Http','System.Web.Extensions') | ForEach-Object { [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $framework ($_+'.dll'))) }
    @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll') | ForEach-Object { [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $sdk $_)) }
)
if(!('WeiMirrorBuild.FileResource' -as [type])) { Add-Type -TypeDefinition 'namespace WeiMirrorBuild { public class FileResource { private readonly string path; public FileResource(string file) { path=file; } public System.IO.Stream Open() { return System.IO.File.OpenRead(path); } } }' }
function Resource([string]$Name,[string]$Path) {
    $provider=[WeiMirrorBuild.FileResource]::new($Path)
    [Microsoft.CodeAnalysis.ResourceDescription]::new($Name,[Func[IO.Stream]]$provider.Open,$true)
}
function Emit([string]$Target,[string]$Entry,[Microsoft.CodeAnalysis.Platform]$Platform,[bool]$Worker) {
    $kind=if($Worker){[Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication}else{[Microsoft.CodeAnalysis.OutputKind]::WindowsApplication}
    $options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new($kind).WithPlatform($Platform).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true).WithMainTypeName($Entry)
    $comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create([IO.Path]::GetFileNameWithoutExtension($Target),$trees,$refs,$options)
    $resources=[Collections.Generic.List[Microsoft.CodeAnalysis.ResourceDescription]]::new()
    $resources.Add((Resource 'WeiMirror.NativeCore.dll' $nativeCore))
    $resources.Add((Resource 'WeiMirror.ico' (Join-Path $root 'WeiMirror.ico')))
    if(!$Worker) {
        $resources.Add((Resource 'WeiMirror.Source.zip' $archive))
        $resources.Add((Resource 'WeiMirror.LatencyTest.html' (Join-Path $root 'LatencyTest.html')))
        foreach($asset in (Get-ChildItem -LiteralPath (Join-Path $root 'ui') -Recurse -File)) {
            $resources.Add((Resource ('WeiMirror.Ui/'+[IO.Path]::GetRelativePath((Join-Path $root 'ui'),$asset.FullName).Replace('\','/')) $asset.FullName))
        }
    }
    $processor=switch($Platform.ToString()){'X86'{'x86'}'Arm64'{'arm64'}default{'amd64'}}
    $xml=[IO.File]::ReadAllText((Join-Path $root 'manifest.xml')).Replace('processorArchitecture="amd64"',('processorArchitecture="'+$processor+'"'))
    $manifest=[IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($xml));$icon=[IO.File]::OpenRead((Join-Path $root 'WeiMirror.ico'))
    $win=$comp.CreateDefaultWin32Resources($true,$false,$manifest,$icon)
    $output=[IO.File]::Create($Target)
    try {
        $result=$comp.Emit($output,$null,$null,$win,$resources)
        if(!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    } finally {$output.Dispose();$win.Dispose();$icon.Dispose();$manifest.Dispose()}
}
$worker=Join-Path $root 'work\WeiMirror.Engine.exe'
Emit $worker 'MirrorDesk.EngineWorkerProgram' ([Microsoft.CodeAnalysis.Platform]::X64) $true
foreach($arch in $Architecture) {
    $destination=if($Architecture.Count -eq 1){$outDir}else{Join-Path $outDir $arch}
    [IO.Directory]::CreateDirectory($destination) | Out-Null
    $platform=switch($arch){'x86'{[Microsoft.CodeAnalysis.Platform]::X86}'arm'{[Microsoft.CodeAnalysis.Platform]::Arm64}default{[Microsoft.CodeAnalysis.Platform]::X64}}
    Emit (Join-Path $destination 'WeiMirror.exe') 'MirrorDesk.Program' $platform $false
    [IO.Directory]::CreateDirectory((Join-Path $destination 'engine')) | Out-Null
    Copy-Item -LiteralPath $worker -Destination (Join-Path $destination 'engine\WeiMirror.Engine.exe') -Force
    Copy-Item -LiteralPath (Join-Path $sdk 'Microsoft.Web.WebView2.Core.dll'),(Join-Path $sdk 'Microsoft.Web.WebView2.WinForms.dll') -Destination $destination -Force
    $runtime=if($arch -eq 'arm'){'arm64'}else{$arch}
    Copy-Item -LiteralPath (Join-Path $Dependencies "webview2\runtimes\win-$runtime\native\WebView2Loader.dll") -Destination $destination -Force
    $sevenZipDirectory=Join-Path $destination '7zip'
    [IO.Directory]::CreateDirectory($sevenZipDirectory) | Out-Null
    Copy-Item -LiteralPath $sevenZip -Destination $sevenZipDirectory -Force
    $scrcpy=Get-ChildItem -LiteralPath (Join-Path $Dependencies "scrcpy-$runtime") -Directory | Select-Object -First 1
    if(!$scrcpy) { throw "Missing official scrcpy runtime: $arch" }
    [IO.Directory]::CreateDirectory((Join-Path $destination 'scrcpy')) | Out-Null
    Copy-Item -Path (Join-Path $scrcpy.FullName '*') -Destination (Join-Path $destination 'scrcpy') -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $root 'branding\WeiMirror.png') -Destination (Join-Path $destination 'scrcpy\scrcpy.png') -Force
    foreach($name in @('LICENSE.txt','NOTICE.txt')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $destination -Force }
    Copy-Item -Path (Join-Path $root 'packaging\User-Agreement.*.txt') -Destination $destination -Force
    $sku=if($arch -eq 'arm'){'4.8.1'}else{'4.8'}
    $config=@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v$sku"/></startup>
  <runtime><AppContextSwitchOverrides value="Switch.System.IO.UseLegacyPathHandling=false;Switch.System.IO.BlockLongPaths=false"/></runtime>
</configuration>
"@
    $config | Set-Content -Encoding utf8 (Join-Path $destination 'WeiMirror.exe.config')
    $config | Set-Content -Encoding utf8 (Join-Path $destination 'engine\WeiMirror.Engine.exe.config')
    Write-Output (Join-Path $destination 'WeiMirror.exe')
}
