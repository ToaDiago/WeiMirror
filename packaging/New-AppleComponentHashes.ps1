param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'

if((Get-FileHash -LiteralPath $Archive).Hash -ne '97c5ded39a9437069cb24fd4ee59fe9775c1ebcf2700e3fd6305c9e424396bf0') {
    throw 'Apple component hashes must be generated from the official iPhoneMirror v1.8.3 ZIP.'
}
$zip=[IO.Compression.ZipFile]::OpenRead([IO.Path]::GetFullPath($Archive))
$sha=[Security.Cryptography.SHA256]::Create()
$prefix='iPhoneMirror-v1.8.3-win-x64/'
try {
    $lines=@(foreach($entry in $zip.Entries) {
        $name=$entry.FullName.Replace('\','/')
        if($name.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) { $name=$name.Substring($prefix.Length) }
        if($entry.Name -eq '' -or $name -notmatch '^(?:[^/]+|Wireless/[^/]+|(?:Wireless/)?licenses/.+)$') { continue }
        $stream=$entry.Open()
        try { [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()+'  '+$name }
        finally { $stream.Dispose() }
    })
    [IO.File]::WriteAllLines([IO.Path]::GetFullPath($Output),[string[]]$lines,[Text.UTF8Encoding]::new($false))
} finally {
    $sha.Dispose()
    $zip.Dispose()
}
