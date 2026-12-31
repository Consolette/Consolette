# cui: functions for bash (3.2 and later). They do what a program alone cannot do:
# change the folder or run a function of the shell.

# Choose a folder and go there:  ui_cd   ui_cd ~/Projects
ui_cd() {
  local folder
  folder=$(cui folder "${1:-.}") && [ -n "$folder" ] && cd -- "$folder"
}

# The old commands, the newest first, with a zero between them: a command can have more than one line.
_cui_old_commands() {
  fc -rln 1 | sed $'s/^\t[ *]\\{0,1\\}/\001/' | tr '\001' '\000'
}

# Find an old command. You can change it, Enter runs it:  ui_history   ui_history docker
ui_history() {
  local line
  line=$(_cui_old_commands | cui search --title "Old commands" --unique --query "$*") || return
  case $line in
    '') return ;;
    *$'\n'*) line=$(printf '%s' "$line" | cui write "Run" --language bash) || return ;;
    *) line=$(cui ask "Run" --value "$line") || return ;;
  esac
  history -s -- "$line"
  eval "$line"
}

# Run a command or a function behind a spinner:  ui_run "Build" make all
# Its output is shown only when it fails. The exit code is the one of the command, whatever the script has set
# (set -e, pipefail, a trap) and also when a function ends with "exit".
ui_run() {
  if [ $# -lt 2 ]; then
    cui error 'ui_run needs a text and a command: ui_run "Build" make all'
    return 2
  fi
  ( # in a shell of its own, so nothing here changes the settings of the script; the names cannot hide those of a function
    _cui_text=$1 _cui_set=$- _cui_trap=
    shift
    case $- in *E*) _cui_trap=$(trap -p ERR); trap - ERR ;; esac
    set +e
    _cui_log=$(mktemp "${TMPDIR:-/tmp}/cui.XXXXXX") || exit
    trap 'rm -f -- "$_cui_log"' EXIT
    trap : INT
    (
      trap : INT
      ( eval "$_cui_trap"; case $_cui_set in *e*) set -e ;; esac; "$@" ) >|"$_cui_log" 2>&1 </dev/null
      _cui_code=$?
      echo "$_cui_code"
      exit "$_cui_code"
    ) | cui spin "$_cui_text" --wait --log "$_cui_log"
    _cui_code=${PIPESTATUS[*]}
    if [ "${_cui_code#* }" = 130 ]; then # Ctrl+C: this shell ends by the same signal, or the script would go on with its next line
      rm -f -- "$_cui_log"
      trap - EXIT INT
      kill -INT "$(exec sh -c 'echo $PPID')"
    fi
    exit "${_cui_code% *}"
  )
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
# --show
# On the terminal the output of a command becomes a table, or whatever "cui show" makes of it. In a pipe, in $(...) and
# in a file it stays as it is, and the exit code is always the one of the command.
_cui_show() {
  if [ -t 1 ]; then
    command "$@" | command cui show
    return "${PIPESTATUS[0]}"
  fi
  command "$@"
}
# --keys
# Ctrl+R finds an old command, Alt+C goes to a folder, Alt+T is Enter with "| cui show" at the end of the line.
# Ctrl+R needs bash 4 or later. Before it a function cannot change the line either, so there Alt+T types the words.
_cui_history_key() {
  local line
  line=$(_cui_old_commands | cui search --title "Old commands" --unique --query "$READLINE_LINE") && [ -n "$line" ] && READLINE_LINE=$line && READLINE_POINT=${#line}
}
_cui_show_key() {
  case $READLINE_LINE in *'| cui show' | *[\;\&\|]) ;; *[![:space:]]*) READLINE_LINE="$READLINE_LINE | cui show" ;; esac
}
if [ "${BASH_VERSINFO[0]}" -ge 4 ]; then
  bind -x '"\C-r": _cui_history_key'
  bind -x '"\C-x\C-t": _cui_show_key'
  bind '"\et": "\C-x\C-t\n"'
else
  bind '"\C-x\C-t": end-of-line' # in the vi mode Ctrl+E is only a letter
  bind '"\et": "\C-x\C-t | cui show\n"'
fi
bind '"\ec": "\C-uui_cd\n"'
