# cui: functions for zsh. They do what a program alone cannot do: change the
# folder, fill the command line or run a function of the shell.

# Choose a folder and go there:  ui_cd   ui_cd ~/Projects
ui_cd() {
  local folder
  folder=$(cui folder "${1:-.}") && [[ -n $folder ]] && cd -- "$folder"
}

# The old commands, the newest first, with a zero between them: a command can have more than one line.
_cui_old_commands() {
  zmodload zsh/parameter
  print -rN -- "${(@)history}"
}

# Find an old command and put it on the command line:  ui_history   ui_history docker
ui_history() {
  local line
  line=$(_cui_old_commands | cui search --title "Old commands" --unique --query "$*") && [[ -n $line ]] && print -rz -- "$line"
}

# Run a command or a function behind a spinner:  ui_run "Build" make all
# Its output is shown only when it fails. The exit code is the one of the command, whatever the script has set
# (set -e, pipefail) and also when a function ends with "exit".
ui_run() {
  if (( $# < 2 )); then
    cui error 'ui_run needs a text and a command: ui_run "Build" make all'
    return 2
  fi
  ( # in a shell of its own, so nothing here changes the settings of the script; the names cannot hide those of a function
    zmodload zsh/parameter
    local _cui_text=$1 _cui_exit=$options[errexit] _cui_return=$options[errreturn] _cui_log _cui_code _cui_stop
    shift
    setopt no_err_exit no_err_return
    _cui_log=$(mktemp "${TMPDIR:-/tmp}/cui.XXXXXX") || exit
    trap 'rm -f -- "$_cui_log"' EXIT
    trap '_cui_stop=1' INT
    (
      trap : INT
      ( options[errexit]=$_cui_exit; options[errreturn]=$_cui_return; "$@" ) >|"$_cui_log" 2>&1 </dev/null
      _cui_code=$?
      print -r -- $_cui_code
      exit $_cui_code
    ) | cui spin "$_cui_text" --wait --log "$_cui_log"
    _cui_code=$pipestatus[1]
    if [[ -n $_cui_stop ]]; then # Ctrl+C: this shell ends by the same signal, or the script would go on with its next line
      rm -f -- "$_cui_log"
      trap - EXIT INT
      kill -INT "$(exec sh -c 'echo $PPID')"
    fi
    exit $_cui_code
  )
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
# --show
# On the terminal the output of a command becomes a table, or whatever "cui show" makes of it. In a pipe, in $(...) and
# in a file it stays as it is, and the exit code is always the one of the command.
_cui_show() {
  if [[ -t 1 ]]; then
    command "$@" | command cui show
    return $pipestatus[1]
  fi
  command "$@"
}
# --keys
# Ctrl+R finds an old command, Alt+C goes to a folder, Alt+T is Enter with "| cui show" at the end of the line.
_cui_history_key() {
  local line
  line=$(_cui_old_commands | cui search --title "Old commands" --unique --query "$BUFFER") && [[ -n $line ]] && BUFFER=$line && CURSOR=$#BUFFER
  zle reset-prompt
}
_cui_folder_key() {
  local folder
  folder=$(cui folder .) && [[ -n $folder ]] && cd -- "$folder"
  zle reset-prompt
}
_cui_show_key() {
  if [[ $BUFFER == *[^[:space:]]* && $BUFFER != *'| cui show' ]]; then
    # Only a line that is whole gets the words: not "echo one;", and not a text without its second quote. zsh reads it here and runs nothing.
    { functions[_cui_line]="$PREBUFFER$BUFFER | cui show" } 2>/dev/null
    (( $+functions[_cui_line] )) && unfunction _cui_line && BUFFER+=' | cui show'
  fi
  zle accept-line
}
zle -N _cui_history_key
zle -N _cui_folder_key
zle -N _cui_show_key
bindkey '^R' _cui_history_key
bindkey '^[c' _cui_folder_key
bindkey '^[t' _cui_show_key
