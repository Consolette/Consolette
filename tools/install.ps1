# Installs the command "cui" for Windows:
#   irm https://github.com/Consolette/Consolette/releases/latest/download/install.ps1 | iex
# It goes to %LOCALAPPDATA%\Programs\cui, or to the folder in CUI_DIR, and that folder is added to your PATH.

# In a block of its own, so the settings of your window stay as they are.
& {
  $ErrorActionPreference = 'Stop'
  $ProgressPreference = 'SilentlyContinue'
  $protocol = [Net.ServicePointManager]::SecurityProtocol
  [Net.ServicePointManager]::SecurityProtocol = $protocol -bor [Net.SecurityProtocolType]::Tls12

  $dir = if ($env:CUI_DIR) { $env:CUI_DIR } else { Join-Path $env:LOCALAPPDATA 'Programs\cui' }
  $path = if ($env:CUI_VERSION) { "download/$env:CUI_VERSION" } else { 'latest/download' }
  $from = if ($env:CUI_FROM) { $env:CUI_FROM } else { "https://github.com/Consolette/Consolette/releases/$path" }
  $arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64' -or $env:PROCESSOR_ARCHITEW6432 -eq 'ARM64') { 'arm64' } else { 'x64' }
  $file = "cui-win-$arch.zip"

  $tmp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
  New-Item -ItemType Directory $tmp | Out-Null
  try {
    Write-Host "Loading $file ..."
    Invoke-WebRequest "$from/$file" -OutFile "$tmp\$file" -UseBasicParsing
    Invoke-WebRequest "$from/checksums.txt" -OutFile "$tmp\checksums.txt" -UseBasicParsing
    $want = (Get-Content "$tmp\checksums.txt" | Where-Object { $_ -match "\s\*?$([regex]::Escape($file))$" }) -replace '\s.*$', ''
    if (-not $want -or $want -ne (Get-FileHash "$tmp\$file" -Algorithm SHA256).Hash) { throw 'The file is damaged: its checksum is wrong. Nothing was installed.' }
    Expand-Archive "$tmp\$file" "$tmp\cui" -Force
    New-Item -ItemType Directory $dir -Force | Out-Null
    Copy-Item "$tmp\cui\cui.exe" $dir -Force
  } finally {
    [Net.ServicePointManager]::SecurityProtocol = $protocol
    Remove-Item $tmp -Recurse -Force
  }

  # The registry gives the PATH as it was written: an entry such as %USERPROFILE%\bin stays as it is.
  $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Environment')
  try {
    $user = [string]$key.GetValue('Path', '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
    $known = $user -split ';' | ForEach-Object { [Environment]::ExpandEnvironmentVariables($_).TrimEnd('\') }
    if ($known -notcontains $dir.TrimEnd('\')) {
      $kind = if ($key.GetValueNames() -contains 'Path') { $key.GetValueKind('Path') } else { [Microsoft.Win32.RegistryValueKind]::ExpandString }
      $key.SetValue('Path', $(if ($user) { "$dir;$user" } else { $dir }), $kind)
      [Environment]::SetEnvironmentVariable('CUI_INSTALL', $null, 'User') # there is no such variable, but new windows hear of the change
    }
  } finally { $key.Close() }
  if (($env:Path -split ';') -notcontains $dir) { $env:Path = "$dir;$env:Path" }
  & "$dir\cui.exe" ok "cui $(& "$dir\cui.exe" --version) is in $dir"
  Write-Host 'Tab completion and functions, in $PROFILE:  cui init powershell | Out-String | Invoke-Expression'
}
