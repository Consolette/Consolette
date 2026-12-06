# cui: functions for zsh. They do what a program alone cannot do: change the
# folder, fill the command line or run a function of the shell.

# Choose a folder and go there:  ui_cd   ui_cd ~/Projects
ui_cd() {
  local folder
  folder=$(cui folder "${1:-.}") && [[ -n $folder ]] && cd -- "$folder"
}

# Find an old command and put it on the command line:  ui_history   ui_history docker
ui_history() {
  local line
  line=$(fc -rln 1 | cui search --title "Old commands" --unique --query "$*") && [[ -n $line ]] && print -rz -- "$line"
}

# Run a command or a function behind a spinner:  ui_run "Build" make all
# Its output is shown only when it fails. The exit code is the one of the command.
ui_run() {
  local text=$1 log result
  shift
  log=$(mktemp "${TMPDIR:-/tmp}/cui.XXXXXX") || return
  ( "$@" >"$log" 2>&1 </dev/null; print -r -- $? ) | cui spin "$text" --wait --log "$log"
  result=$pipestatus[2]
  rm -f -- "$log"
  return $result
}

# Show a menu and run what is chosen:  ui_menu "Server" Start "make start" Stop "make stop"
ui_menu() {
  local title=$1 choice
  shift
  local -a names commands
  while (( $# > 1 )); do names+=("$1"); commands+=("$2"); shift 2; done
  choice=$(cui select --title "$title" --index -- "${names[@]}") || return
  eval "${commands[choice]}"
}
# --keys
# Ctrl+R finds an old command, Alt+C goes to a folder.
_cui_history_key() {
  local line
  line=$(fc -rln 1 | cui search --title "Old commands" --unique --query "$BUFFER") && [[ -n $line ]] && BUFFER=$line && CURSOR=$#BUFFER
  zle reset-prompt
}
_cui_folder_key() {
  local folder
  folder=$(cui folder .) && [[ -n $folder ]] && cd -- "$folder"
  zle reset-prompt
}
zle -N _cui_history_key
zle -N _cui_folder_key
bindkey '^R' _cui_history_key
bindkey '^[c' _cui_folder_key
