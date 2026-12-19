param([switch]$Remove,[switch]$NoHotkey)
$ErrorActionPreference='Stop'
$exe=Join-Path $PSScriptRoot 'PicoHeadsetOnly.exe'
if(!$Remove -and !(Test-Path -LiteralPath $exe)){throw 'Run Build.cmd first.'}
$menu=[Environment]::GetFolderPath('Programs')
$w=New-Object -ComObject WScript.Shell
$items = [ordered]@{'PICO Headset Only'='toggle'; 'PICO Headset Only - Settings'='settings'; 'PICO Headset Only - Restore'='off'}
foreach($item in $items.Keys){
    $path=Join-Path $menu ($item+'.lnk')
    if((Test-Path -LiteralPath $path) -and $w.CreateShortcut($path).TargetPath -ne $exe){
        throw "A shortcut already points elsewhere. Remove it from the original folder first. $item"
    }
}
if(!$Remove -and !$NoHotkey){
    foreach($folder in $menu,[Environment]::GetFolderPath('DesktopDirectory')){
        foreach($file in Get-ChildItem -LiteralPath $folder -Filter '*.lnk' -File){
            $other=$w.CreateShortcut($file.FullName)
            if($other.Hotkey -match '^(Alt\+Ctrl|Ctrl\+Alt)\+F7$' -and $other.TargetPath -ne $exe){
                Write-Warning 'Ctrl+Alt+F7 is already assigned. Installing shortcuts without a hotkey.'
                $NoHotkey=$true
            }
        }
    }
}
foreach($item in $items.Keys){
    $path=Join-Path $menu ($item+'.lnk')
    if($Remove){
        if(Test-Path -LiteralPath $path){Remove-Item -LiteralPath $path}
        continue
    }
    $lnk=$w.CreateShortcut($path)
    $lnk.TargetPath=$exe
    $lnk.Arguments=$items[$item]
    $lnk.WorkingDirectory=$PSScriptRoot
    $lnk.IconLocation="$env:SystemRoot\System32\imageres.dll,109"
    $lnk.Hotkey=if($items[$item] -eq 'toggle' -and !$NoHotkey){'CTRL+ALT+F7'}else{''}
    $lnk.Save()
}
if($Remove){'Shortcuts removed.'}else{'Start menu shortcuts created.'}
