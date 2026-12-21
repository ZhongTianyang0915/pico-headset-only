param([switch]$Remove,[switch]$NoHotkey)
$ErrorActionPreference='Stop'
# Some Windows PowerShell hosts report the shell language rather than the display language.
function Get-UserInterfaceLanguage {
    try {
        if(!('LocaleProbe.WindowsUI' -as [type])){
            Add-Type -Namespace LocaleProbe -Name WindowsUI -MemberDefinition '[System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern ushort GetUserDefaultUILanguage();'
        }
        [Globalization.CultureInfo]::GetCultureInfo([LocaleProbe.WindowsUI]::GetUserDefaultUILanguage()).Name
    } catch { [Globalization.CultureInfo]::CurrentUICulture.Name }
}

$languageFile=Join-Path $env:LOCALAPPDATA 'PicoHeadsetOnly\language.txt'
try{$language=[IO.File]::ReadAllText($languageFile).Trim().ToLowerInvariant()}
catch [IO.IOException]{$language='auto'}
catch [UnauthorizedAccessException]{$language='auto'}
if($language -notin 'en','zh-hans','zh-hant'){
    $uiCulture=[Globalization.CultureInfo]::GetCultureInfo((Get-UserInterfaceLanguage))
    if($uiCulture.Name -match '^zh-(TW|HK|MO|CHT|Hant(?:-.+)?)$'){$language='zh-hant'}
    elseif($uiCulture.TwoLetterISOLanguageName -eq 'zh'){$language='zh-hans'}
    else{$language='en'}
}

$labels=@{
    en=@{
        Names=@('PICO Headset Only','PICO Headset Only - Settings','PICO Headset Only - Restore')
        MissingBuild='Run Build.cmd first.'
        Conflict='The following shortcut points to another installation. Remove it from the original folder first.'
        HotkeyInUse='Ctrl+Alt+F7 is already assigned. Installing shortcuts without a hotkey.'
        Removed='Shortcuts removed.'
        Created='Start menu shortcuts created.'
    }
    'zh-hans'=@{
        Names=@('PICO 仅头显显示','PICO 仅头显显示 - 设置','PICO 仅头显显示 - 恢复')
        MissingBuild='请先运行 Build.cmd。'
        Conflict='以下快捷方式指向另一处安装。请先从原安装文件夹移除该快捷方式。'
        HotkeyInUse='Ctrl+Alt+F7 已被占用，将安装不带快捷键的快捷方式。'
        Removed='已移除快捷方式。'
        Created='已创建开始菜单快捷方式。'
    }
    'zh-hant'=@{
        Names=@('PICO 僅頭顯顯示','PICO 僅頭顯顯示 - 設定','PICO 僅頭顯顯示 - 還原')
        MissingBuild='請先執行 Build.cmd。'
        Conflict='下列捷徑指向另一個安裝位置。請先從原本的安裝資料夾移除捷徑。'
        HotkeyInUse='Ctrl+Alt+F7 已被使用，將安裝沒有快速鍵的捷徑。'
        Removed='已移除捷徑。'
        Created='已建立開始功能表捷徑。'
    }
}
$selected=$labels[$language]
$exe=Join-Path $PSScriptRoot 'PicoHeadsetOnly.exe'
if(!$Remove -and !(Test-Path -LiteralPath $exe)){throw $selected.MissingBuild}
$menu=[Environment]::GetFolderPath('Programs')
$w=New-Object -ComObject WScript.Shell
$commands=@('toggle','settings','off')
$obsolete=@()
foreach($labelSet in $labels.Values){
    for($i=0;$i -lt $commands.Count;$i++){
        $name=$labelSet.Names[$i]
        $path=Join-Path $menu ($name+'.lnk')
        if(!(Test-Path -LiteralPath $path)){continue}
        $link=$w.CreateShortcut($path)
        $owned=$link.TargetPath -eq $exe -and $link.Arguments -eq $commands[$i]
        $current=$name -eq $selected.Names[$i]
        if(!$Remove -and $current -and !$owned){throw ($selected.Conflict+' '+$name)}
        if($owned -and ($Remove -or !$current)){$obsolete+=$path}
    }
}
if(!$Remove){
    if(!$NoHotkey){
        foreach($folder in $menu,[Environment]::GetFolderPath('DesktopDirectory')){
            foreach($file in Get-ChildItem -LiteralPath $folder -Filter '*.lnk' -File){
                $other=$w.CreateShortcut($file.FullName)
                if($other.Hotkey -match '^(Alt\+Ctrl|Ctrl\+Alt)\+F7$' -and $other.TargetPath -ne $exe){
                    Write-Warning $selected.HotkeyInUse
                    $NoHotkey=$true
                }
            }
        }
    }
    for($i=0;$i -lt $commands.Count;$i++){
        $path=Join-Path $menu ($selected.Names[$i]+'.lnk')
        $link=$w.CreateShortcut($path)
        $link.TargetPath=$exe
        $link.Arguments=$commands[$i]
        $link.WorkingDirectory=$PSScriptRoot
        $link.IconLocation="$env:SystemRoot\System32\imageres.dll,109"
        $link.Hotkey=''
        $link.Save()
    }
}
foreach($path in $obsolete){Remove-Item -LiteralPath $path}
if(!$Remove -and !$NoHotkey){
    $toggle=$w.CreateShortcut((Join-Path $menu ($selected.Names[0]+'.lnk')))
    $toggle.Hotkey='CTRL+ALT+F7'
    $toggle.Save()
}
if($Remove){$selected.Removed}else{$selected.Created}
