# cui: functions for bash (3.2 and later). They do what a program alone cannot do:
# change the folder or run a function of the shell.

# Choose a folder and go there:  ui_cd   ui_cd ~/Projects
ui_cd() {
  local folder
  folder=$(cui folder "${1:-.}") && [ -n "$folder" ] && cd -- "$folder"
}

# Find an old command. You can change it, Enter runs it:  ui_history   ui_history docker
ui_history() {
  local line
  line=$(fc -rln 1 | sed 's/^[[:space:]]*//' | cui search --title "Old commands" --unique --query "$*") || return
  [ -n "$line" ] || return
  line=$(cui ask "Run" --value "$line") || return
  history -s -- "$line"
  eval "$line"
}

# Run a command or a function behind a spinner:  ui_run "Build" make all
# Its output is shown only when it fails. The exit code is the one of the command.
ui_run() {
  local text=$1 log result
  shift
  log=$(mktemp "${TMPDIR:-/tmp}/cui.XXXXXX") || return
  ( "$@" >"$log" 2>&1 </dev/null; echo $? ) | cui spin "$text" --wait --log "$log"
  result=${PIPESTATUS[1]}
  rm -f -- "$log"
  return "$result"
}

# Show a menu and run what is chosen:  ui_menu "Server" Start "make start" Stop "make stop"
ui_menu() {
  local title=$1 choice
  shift
  local names commands
  names=()
  commands=()
  while [ $# -gt 1 ]; do names+=("$1"); commands+=("$2"); shift 2; done
  choice=$(cui select --title "$title" --index -- "${names[@]}") || return
  eval "${commands[choice-1]}"
}
# --keys
# Ctrl+R finds an old command, Alt+C goes to a folder. Ctrl+R needs bash 4 or later.
_cui_history_key() {
  local line
  line=$(fc -rln 1 | sed 's/^[[:space:]]*//' | cui search --title "Old commands" --unique --query "$READLINE_LINE") && [ -n "$line" ] && READLINE_LINE=$line && READLINE_POINT=${#line}
}
if [ "${BASH_VERSINFO[0]}" -ge 4 ]; then bind -x '"\C-r": _cui_history_key'; fi
bind '"\ec": "\C-uui_cd\n"'
