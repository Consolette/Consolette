# Checks the functions for PowerShell on Windows, in PowerShell 7 and in Windows PowerShell 5.1:
#   pwsh -File tests/shell/windows_check.ps1 <folder with cui.exe>
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
$env:Path = "$((Resolve-Path $Folder).Path);$env:Path"
$env:NO_COLOR = '1'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$script:failed = 0

function Check([string]$Name, [bool]$Ok, $Detail) {
  if ($Ok) { Write-Host "  [PASS] $Name" } else { $script:failed++; Write-Host "  [FAIL] $Name`n$($Detail | Out-String)" }
}

function Complete([string]$Line) { [System.Management.Automation.CommandCompletion]::CompleteInput($Line, $Line.Length, $null).CompletionMatches.CompletionText }

Write-Host "PowerShell $($PSVersionTable.PSVersion)"
cui init powershell | Out-String | Invoke-Expression

Check 'Tab finishes the command' ((Complete 'cui tab') -contains 'table') (Complete 'cui tab')
Check 'Tab finishes an option' ((Complete 'cui table --tit') -contains '--title') (Complete 'cui table --tit')
Check 'Tab finishes a value' ((Complete 'cui table --style RoundedZ') -contains 'RoundedZebra') (Complete 'cui table --style RoundedZ')

# The letter is made from its number: Windows PowerShell reads files without a mark in another encoding.
$letter = [string][char]0x161
$rows = [pscustomobject]@{ Name = 'api'; Load = 41 }, [pscustomobject]@{ Name = "db$letter"; Load = 77 }
$text = $rows | Show-UITable -Style Ascii | Out-String
Check 'Objects become a table, with letters outside English' ($text -match "db$letter\s+\|\s+77") $text
$text = $rows | Show-UITable Name | Out-String
Check 'Only the chosen properties are shown' ($text -match 'api' -and $text -notmatch '41') $text
$text = $rows | Show-UI | Out-String
Check 'Show-UI makes a table of objects' ($text -match "db$letter\s+77" -and $text -match 'Load') $text
$text = 'one   two', '', 'three' | Show-UI | Out-String
Check 'Show-UI leaves a text as it is' (($text -replace "`r") -eq "one   two`n`nthree`n") $text
# What Enter puts behind a line with "--show", and Alt+T without a list. The keys themselves are checked on Linux, in a real terminal.
$list = 'whoami', 'Get-Process', 'git log'
foreach ($one in @(
    @('whoami', $list, ' | cui show'), @('WHOAMI /user', $list, ' | cui show'), @('git log -3 -- a,b', $list, ' | cui show'), @('Get-Process -Id 1', $list, ' | Show-UI'),
    @('git status', $list, $null), @('git logs', $list, $null), @('whoami; whoami', $list, $null), @('whoami > a.txt', $list, $null), @('whoami | more', $list, $null),
    @('$x = whoami', $list, $null), @('', $list, $null), @('', $null, $null), @('whoami (', $list, $null), @('cui show a.csv', $null, $null), @('1 + 2', $null, $null),
    @('Get-Process | Sort-Object Id', $null, ' | Show-UI'), @('Get-Process | Show-UI', $null, $null), @('ipconfig', $null, ' | cui show'))) {
  $more = Get-CuiShow $one[0] $one[1]
  Check "Behind '$($one[0])' comes '$($one[2])'" ($more -eq $one[2]) $more
}
$script = cui init powershell --keys --show 'whoami,Get-Process' | Out-String
$tokens = $null; $mistakes = $null
[void][System.Management.Automation.Language.Parser]::ParseInput($script, [ref]$tokens, [ref]$mistakes)
Check 'The script with keys and commands can be read' (-not $mistakes -and $script -match "Add-CuiShow 'whoami', 'Get-Process'") $mistakes
# What the functions make of files, processes, hash tables and all the others, in a new PowerShell of the same version.
& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot/objects.ps1"
$script:failed += [Math]::Abs($LASTEXITCODE)
$text = $rows | Show-UIChart Name Load | Out-String
Check 'Objects become a chart' ($text -match 'api .*41') $text
$text = 'one', 'two' | Show-UIPane -Title Hi -Style Ascii | Out-String
Check 'Text gets a frame' ($text -match 'Hi' -and $text -match '\| two') $text
$text = Write-UI 'Deploy <bold>done</>' | Out-String
Check 'Text with styles' ($text.Trim() -eq 'Deploy done') $text
$value = Invoke-UI 'Load' { 40 + 2 }
Check 'A script block behind a spinner gives its output' ($value -eq 42) $value
$message = try { Invoke-UI 'Bad' { throw 'the reason' } } catch { "$_" }
Check 'An error in a script block comes through' ($message -match 'the reason') $message
$null = Invoke-UI 'Bad' { cmd /c 'exit 3' }
Check 'A program that fails behind a spinner keeps its code' ($LASTEXITCODE -eq 3) $LASTEXITCODE
$tokens = $null; $mistakes = $null
[void][System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path "$PSScriptRoot/../../tools/install.ps1").Path, [ref]$tokens, [ref]$mistakes)
Check 'The script that installs cui can be read' (-not $mistakes) $mistakes
# With "Stop", Windows PowerShell 5.1 makes an exception of every line that a program writes to its error output.
$ErrorActionPreference = 'Continue'
$text = cui tabel 2>&1 | Out-String
$code = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
Check 'A wrong command has code 2' ($code -eq 2) $code
Check 'A wrong command names the right one' ($text -match 'cui table') $text

if ($script:failed) { Write-Host "$script:failed failed"; exit 1 }
Write-Host 'all passed'
exit 0
