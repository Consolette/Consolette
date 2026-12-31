# Checks what the functions for PowerShell make of real objects. It runs in Windows PowerShell 5.1 and in PowerShell 7 on every system:
#   pwsh -NoProfile -File tests/shell/objects.ps1      (cui has to be in the PATH)
# shell_check.py and windows_check.ps1 start it. The exit code is the number of checks that failed.
# Only English letters here: Windows PowerShell reads files without a mark in another encoding. So the line below the head is written with "-", and
# the dots between a name and its value with ".".
$ErrorActionPreference = 'Stop'
$env:NO_COLOR = '1'
$env:COLUMNS = '200'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$script:failed = 0

function Check([string]$Name, [bool]$Ok, $Detail) {
  if ($Ok) { Write-Host "  [PASS] $Name" } else { $script:failed++; Write-Host "  [FAIL] $Name`n$($Detail | Out-String)" }
}

function Get-Lines([scriptblock]$Work) {
  $text = try { & $Work | Out-String -Width 200 } catch { "error: $_" }
  @(($text -replace "`r" -replace [char]0x2500, '-' -replace [char]0xB7, '.' -replace '\x1b\[[0-9;]*m').TrimEnd("`n") -split "`n" | ForEach-Object { $_.TrimEnd() })
}

# Compares the whole text.
function Same([string]$Name, [scriptblock]$Work, [string[]]$Lines) {
  $found = Get-Lines $Work
  Check $Name (($found -join "`n") -ceq ($Lines -join "`n")) (@('--- wanted') + $Lines + @('--- found') + $found)
}

# The names of the columns: what stands above the line. PowerShell itself writes them in the same place.
function Get-Head([scriptblock]$Work) {
  $before = ''
  foreach ($line in Get-Lines $Work) { if ($line -match '^[ -]*--[ -]*$') { return $before.Trim() -split '\s+' -join ' ' } else { $before = $line } }
}

$folder = Join-Path ([System.IO.Path]::GetTempPath()) "cui-objects-$PID"
$null = New-Item -ItemType Directory -Path $folder, (Join-Path $folder 'docs')
foreach ($file in 'notes.txt', 'plan.md', 'docs/guide.md') { [System.IO.File]::WriteAllText((Join-Path $folder $file), 'hello') }
Set-Location -LiteralPath $folder
try {
  cui init powershell | Out-String | Invoke-Expression
  $web = [pscustomobject]@{ Name = 'web'; Town = 'London'; Load = 41 }
  $db = [pscustomobject]@{ Name = 'db'; Town = 'Leeds'; Load = 77 }
  $api = [pscustomobject]@{ Name = 'api'; Town = 'London'; Load = 5 }
  $servers = $web, $db, $api

  Same 'Objects become a table' { $servers | Show-UI } @(
    'Name  Town    Load', '------------------', 'web   London    41', 'db    Leeds     77', 'api   London     5')
  Same 'A list that comes as one object has its rows too' { , $servers | Show-UITable Name, Load } @(
    'Name  Load', '----------', 'web     41', 'db      77', 'api      5')
  Same 'Rows stand under headings' { $servers | Show-UITable Name, Load -GroupBy Town -Total } @(
    'Name   Load', '-----------', 'London', 'web      41', 'api       5', '', 'Leeds', 'db       77', '-----------', 'Total   123')
  Same 'One thing with many facts is a list' { [pscustomobject]@{ Name = 'web'; Town = 'London'; Load = 41; Port = 80; Owner = 'Ann' } | Show-UI } @(
    'Name .... web', 'Town .... London', 'Load .... 41', 'Port .... 80', 'Owner ... Ann')
  Same 'One hash table is a list' { [ordered]@{ Name = 'web'; Load = 41 } | Show-UI } @('Name ... web', 'Load ... 41')
  Same 'Several hash tables are rows' { [ordered]@{ Name = 'web'; Load = 41 }, [ordered]@{ Name = 'db'; Load = 77 } | Show-UITable } @(
    'Name  Load', '----------', 'web     41', 'db      77')
  Same 'Rows of a file show all their columns' { 'a,b,c,d,e,f,g,h,i,j', '0,1,2,3,4,5,6,7,8,9' | ConvertFrom-Csv | Show-UITable } @(
    'a  b  c  d  e  f  g  h  i  j', '----------------------------', '0  1  2  3  4  5  6  7  8  9')
  Same 'Nothing shows nothing' { @() | Show-UI; $null | Show-UI; @() | Show-UITable; @() | Show-UIChart Name Load; @() | Select-UI } @('')

  $culture = [System.Threading.Thread]::CurrentThread.CurrentCulture
  try {
    [System.Threading.Thread]::CurrentThread.CurrentCulture = [cultureinfo]::GetCultureInfo('de-DE')
    Same 'A day is written as in the country, a number and a list as everywhere' {
      [pscustomobject]@{ Day = [datetime]'2026-12-24 09:05'; Price = 1234.5; Ports = 80, 443; Open = $true } | Show-UITable
    } @('Day                   Price  Ports    Open', '------------------------------------------', '24.12.2026 09:05:00  1234.5  80, 443  true')
  } finally { [System.Threading.Thread]::CurrentThread.CurrentCulture = $culture }

  # The columns are the ones that PowerShell shows, whatever they are on this system.
  foreach ($one in { Get-ChildItem }, { Get-Item notes.txt }, { Get-Process -Id $PID }, { Get-Command Get-Item, Get-Date }, { Get-ChildItem env:PATH }, { Get-Alias ft },
      { [System.Net.IPEndPoint]::new([System.Net.IPAddress]::Loopback, 80) }) { # PowerShell has no view of its own for the last one
    $wanted = Get-Head { & $one | Format-Table }
    $found = Get-Head { & $one | Show-UI }
    Check "The columns of$one" ($wanted -and $found -ceq $wanted) "wanted: $wanted`nfound: $found"
  }
  $far = [System.Management.Automation.PSSerializer]::Deserialize([System.Management.Automation.PSSerializer]::Serialize((Get-Item notes.txt)))
  $wanted = Get-Head { Get-Item notes.txt | Format-Table }
  $found = Get-Head { $far | Show-UI }
  Check 'What comes from a job or another computer has them too' ($found -ceq $wanted) "wanted: $wanted`nfound: $found"
  $text = Get-Lines { Get-ChildItem -Recurse -File | Show-UI }
  $headings = @($text | Where-Object { $_ -like "*cui-objects-$PID*" } | ForEach-Object { Split-Path $_ -Leaf })
  Check 'Files of several folders stand under their folder' ($headings.Count -eq 2 -and $headings -contains 'docs' -and ($text -join "`n") -match 'docs\n[^\n]*guide\.md') $text
  $text = Get-Lines { Get-ChildItem -File | Show-UI }
  Check 'Files of one folder have no heading' ($text.Count -eq 4 -and "$text" -notlike "*cui-objects-$PID*") $text

  # What PowerShell writes in its own way stays as it is.
  $table = { Get-Item notes.txt | Format-Table Name, Length }
  Same 'The rows of Format-Table stay' { & $table | Show-UI } (Get-Lines $table)
  Same 'A day, a number and a yes stay what they are' { [datetime]'2026-12-24', 5, $true | Show-UI | ForEach-Object { $_.GetType().Name } } @('DateTime', 'Int32', 'Boolean')
  $line = { Select-String -Path notes.txt -Pattern hello }
  Same 'A line that was found stays' { & $line | Show-UI } (Get-Lines $line)

  $time = [System.Diagnostics.Stopwatch]::StartNew()
  $came = @(& { 'one'; Start-Sleep -Milliseconds 2100; 'two'; Start-Sleep -Milliseconds 900; 'three' } | Show-UI | ForEach-Object { [pscustomobject]@{ Text = $_; At = $time.ElapsedMilliseconds } })
  Check 'Text that goes on is shown while it comes' ("$($came.Text)" -eq 'one two three' -and $came[2].At - $came[1].At -gt 700) $came

  $global:LASTEXITCODE = 3
  $null = $servers | Show-UI
  Check 'Show-UI keeps the exit code of the program before it' ($LASTEXITCODE -eq 3) $LASTEXITCODE
  $text = & { Set-StrictMode -Version Latest; Get-Lines { $servers | Show-UI; $web | Show-UITable Name, Load; Get-Item notes.txt | Show-UI; @{ Load = 41 } | Show-UI }; "<$(Get-CuiShow 'no-such-command a')>" }
  Check 'A strict profile changes nothing' ("$text" -notmatch 'error' -and "$text" -match 'London' -and "$text" -match 'notes\.txt' -and "$text" -match 'Load \.\.\. 41' -and "$text" -like '*< | Show-UI>') $text

  # What Enter and Alt+T put behind a line.
  Set-Alias pods whoami
  foreach ($one in @(@('pods', ' | cui show'), @('ls', $(if ((Get-Command ls).CommandType -eq 'Application') { ' | cui show' } else { ' | Show-UI' })), @('Get-Item a | ft', ''), @('Get-Item a | Format-List *', ''),
      @('Get-Item a;', ''), @('cui table a,b', ''), @('Get-Item a | Show-UITable Name', ''))) {
    $more = "$(Get-CuiShow $one[0])"
    Check "Behind '$($one[0])' comes '$($one[1])'" ($more -eq $one[1]) $more
  }
} finally {
  Set-Location -LiteralPath ([System.IO.Path]::GetTempPath())
  Remove-Item -LiteralPath $folder -Recurse -Force
}

Write-Host "objects: $script:failed failed"
exit $script:failed
