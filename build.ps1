param(
    [string]$Version,
    [string]$Repository,
    [string]$OutputDir,
    [string]$WixDir,
    [string]$PersonalHost,
    [string]$NetFx48Path,
    [string]$WebViewPackage,
    [switch]$Public,
    [switch]$Bundle,
    [switch]$RunTests
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$Version){$Version=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()}
if(!$Repository){$Repository=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'UPDATE-REPOSITORY') -Raw).Trim()}
if($Version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$'){throw 'Expected MAJOR.MINOR.PATCH.'}
$v=[version]$Version
if($v.Major -gt 255 -or $v.Minor -gt 255 -or $v.Build -gt 65535){throw 'Version exceeds Windows Installer limits.'}
if($Repository -notmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_-][A-Za-z0-9_.-]{0,99}$'){throw 'Expected owner/repository.'}
if(!$OutputDir){$OutputDir=Join-Path $PSScriptRoot 'dist'}
$Out=(New-Item -ItemType Directory -Force -Path $OutputDir).FullName
$Build=(New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot '.build') ).FullName
if($Public -and $PersonalHost){throw 'Public build cannot include a personal host.'}
$art=Join-Path $PSScriptRoot 'assets\original-skin'
$embedded=@()
if(!$Public -and !$PersonalHost -and (Test-Path -LiteralPath $art)){
    $embedded+='/define:PERSONAL_HOST'
    $sets=@('original')
    if(Test-Path -LiteralPath (Join-Path $art 'hd')){$sets+='hd'}
    foreach($set in $sets){
        $folder=if($set -eq 'hd'){Join-Path $art 'hd'}else{$art}
        foreach($name in 'stand','happy','shy','surprised','angry','sad_teary','sleepy_confused'){
            $file=Join-Path $folder "$name.png"
            if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing sprite: $file"}
            $embedded+="/resource:$file,Bailu.$set.$name.png"
        }
    }
}
if(!$Public -and !$PersonalHost -and (Test-Path -LiteralPath (Join-Path $art 'whale'))){
    if(!$embedded.Count){$embedded+='/define:PERSONAL_HOST'}
    foreach($outfit in 'maid','basin'){
        $outfitFolder=Join-Path $art "whale\$outfit"
        foreach($set in 'original','hd'){
            $folder=if($set -eq 'hd'){Join-Path $outfitFolder 'hd'}else{$outfitFolder}
            foreach($name in 'pet_stand','pet_face_happy','pet_face_shy','pet_face_surprised','pet_face_angry','pet_face_sad','pet_face_confused'){
                $file=Join-Path $folder "$name.png"
                if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing whale sprite: $file"}
                $embedded+="/resource:$file,Bailu.whale.$outfit.$set.$name.png"
            }
        }
    }
}
$personal=$embedded.Count -gt 0 -or !!$PersonalHost
. (Join-Path $PSScriptRoot 'src\Compiler.ps1')
if(!(Test-Path "$fx\csc.exe")){throw 'Windows .NET Framework 4.8 x64 compiler was not found.'}
if(!$WixDir){
    $Url='https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip'
    $Expected='6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31'
    $WixDir=Join-Path $Build 'wix314'
    $cache=Join-Path $Build 'wix314-binaries.zip'
    if(!(Test-Path -LiteralPath (Join-Path $WixDir 'light.exe'))){
        if(!(Test-Path -LiteralPath $cache)){Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $cache -TimeoutSec 130}
        if((Get-FileHash -LiteralPath $cache -Algorithm SHA256).Hash -ne $Expected){throw 'WiX download SHA-256 does not match.'}
        Expand-Archive -LiteralPath $cache -DestinationPath $WixDir -Force
    }
}
$src=Join-Path $PSScriptRoot 'src'
& (Join-Path $PSScriptRoot 'installer\WebView.ps1') -Build $Build -Package $WebViewPackage
$refs+=@("/r:$Build\Microsoft.Web.WebView2.Core.dll","/r:$Build\Microsoft.Web.WebView2.Wpf.dll")
$assembly=Join-Path $Build 'Version.g.cs'
@"
using System.Reflection;
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content -LiteralPath $assembly -Encoding ASCII
$repoFile=Join-Path $Build 'repo.txt'
Set-Content -LiteralPath $repoFile -Encoding ASCII -Value $Repository
$app=@(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Where-Object { $_.Name -notin @('ArtTool.cs','Host.cs') } | ForEach-Object FullName)
$artTool=Join-Path $Build 'GenArt.exe';$Icon=Join-Path $Build 'Bailu.ico';$Exe=Join-Path $Build 'BailuPet.exe'
& "$fx\csc.exe" @refs /target:exe /main:Bailu.ArtTool "/resource:$repoFile,repo.txt" "/out:$artTool" @app (Join-Path $src 'ArtTool.cs') $assembly
if($LASTEXITCODE){throw "Icon tool build failed: $LASTEXITCODE"}
& $artTool $Icon
if($LASTEXITCODE){throw "Icon generation failed: $LASTEXITCODE"}
$core=Join-Path $Build 'Bailu.Core.dll'
& "$fx\csc.exe" @refs /target:library "/resource:$repoFile,repo.txt" "/out:$core" @app $assembly
if($LASTEXITCODE){throw "App build failed: $LASTEXITCODE"}
if($PersonalHost){
    # Reuse the already compiled resource host from a trusted personal installation.
    $hostFile=(Resolve-Path -LiteralPath $PersonalHost).ProviderPath
    if([Diagnostics.FileVersionInfo]::GetVersionInfo($hostFile).FileVersion -ne '1.2.0.1'){throw 'Unexpected host version.'}
    if($hostFile -ne $Exe){Copy-Item -LiteralPath $hostFile -Destination $Exe -Force}
}else{
    & "$fx\csc.exe" @refs /target:winexe /main:Bailu.Host "/win32manifest:$src\App.manifest" "/win32icon:$Icon" "/reference:$core" "/out:$Exe" @embedded (Join-Path $src 'Host.cs')
    if($LASTEXITCODE){throw "Host build failed: $LASTEXITCODE"}
}
$edition=if($personal){'-personal'}else{''}
$msi=Join-Path $Out "Bailu-$Version$edition-x64.msi"
$wixobj=Join-Path $Build "Bailu$edition.wixobj"
$installer=Join-Path $PSScriptRoot 'installer'
$license=Join-Path $Build 'Install.rtf'
& (Join-Path $installer 'Terms.ps1') -Output $license
$candle=@('-nologo','-arch','x64','-ext','WixUtilExtension',"-dVersion=$Version","-dExe=$Exe","-dCore=$core","-dIcon=$Icon","-dLicense=$license","-dBuild=$Build","-dPersonal=$personal")
& (Join-Path $WixDir 'candle.exe') @candle -out $wixobj (Join-Path $installer 'Bailu.wxs')
if($LASTEXITCODE){throw "WiX compile failed: $LASTEXITCODE"}
& (Join-Path $WixDir 'light.exe') -nologo -ext WixUIExtension -ext WixUtilExtension -cultures:zh-cn -sice:ICE38 -sice:ICE64 -sice:ICE91 -spdb -out $msi $wixobj
if($LASTEXITCODE){throw "MSI link/validation failed: $LASTEXITCODE"}
if($RunTests){
    $smoke=Join-Path $Build 'Smoke.exe';$suite=Join-Path $PSScriptRoot 'tests\Smoke.cs'
    & "$fx\csc.exe" @refs /target:exe /main:Bailu.Smoke /define:TEST_BUILD "/win32manifest:$src\App.manifest" "/resource:$repoFile,repo.txt" "/out:$smoke" @app $suite $assembly
    if($LASTEXITCODE){throw "Test build failed: $LASTEXITCODE"}
    if($personal){& $smoke $msi $Exe}else{& $smoke $msi}
    if($LASTEXITCODE){throw "Smoke tests failed: $LASTEXITCODE"}
}
Get-Item -LiteralPath $msi
if($Bundle){
    $setup=Join-Path $Out "Bailu-$Version$edition-Setup-x64.exe"
    & (Join-Path $installer 'Build-Setup.ps1') -WixDir $WixDir -Msi $msi -Setup $setup -Icon $Icon -WorkDir $Build -Version $Version -NetFx48Path $NetFx48Path
}
