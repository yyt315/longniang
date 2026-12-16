param([Parameter(Mandatory=$true)][string]$Build,[string]$Package)
$ErrorActionPreference='Stop'
$ver='1.0.4402.50'
$expected='CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
if(!$Package){
    $Package=Join-Path $Build "webview2-$ver.nupkg"
    if(!(Test-Path -LiteralPath $Package)){
        $tmp="$Package.$([guid]::NewGuid()).tmp"
        try{
            Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$ver/microsoft.web.webview2.$ver.nupkg" -OutFile $tmp -TimeoutSec 150
            if((Get-FileHash -LiteralPath $tmp).Hash -cne $expected){throw 'WebView2 SDK hash mismatch.'}
            Move-Item -LiteralPath $tmp -Destination $Package
        }finally{if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}}
    }
}
if((Get-FileHash -LiteralPath $Package).Hash -cne $expected){throw 'WebView2 SDK hash mismatch.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).ProviderPath)
try{
    foreach($name in 'lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.Wpf.dll','runtimes/win-x64/native/WebView2Loader.dll','LICENSE.txt','NOTICE.txt'){
        $file=[IO.Path]::GetFileName($name)
        if($file.EndsWith('.txt')){$file='WebView2-'+$file}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($name),(Join-Path $Build $file),$true)
    }
}finally{$zip.Dispose()}
