param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
# Burn and MSI use different RichEdit controls. Use Unicode escapes with an ASCII fallback in both.
$text=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Install.zh-CN.txt') -Encoding UTF8
$rtf=[Text.StringBuilder]::new('{\rtf1\ansi\ansicpg936\deff0\uc1{\fonttbl{\f0\fnil\fcharset134 Microsoft YaHei;}}\viewkind4\pard\lang2052\f0\fs19 ')
foreach($line in $text){
    $heading=$line -match '^(白露桌宠|[一二三四]、)'
    if($heading){[void]$rtf.Append('\b\fs21 ')}
    foreach($c in $line.ToCharArray()){
        $v=[int]$c
        if($v -gt 127){
            if($v -gt 32767){$v-=65536}
            [void]$rtf.Append("\u${v}?")
        }else{
            if($c -in '\','{','}'){[void]$rtf.Append('\')}
            [void]$rtf.Append($c)
        }
    }
    if($heading){[void]$rtf.Append('\b0\fs19')}
    [void]$rtf.AppendLine('\par')
}
[IO.File]::WriteAllText($Output,$rtf.Append('}').ToString(),[Text.Encoding]::ASCII)
