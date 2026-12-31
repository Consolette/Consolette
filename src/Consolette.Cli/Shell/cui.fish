# cui: functions for fish. They do what a program alone cannot do: change the
# folder, fill the command line or run a function of the shell.

function ui_cd --description 'Choose a folder and go there'
    set -l start .
    set -q argv[1]; and set start $argv[1]
    set -l folder (cui folder $start); and test -n "$folder"; and cd -- $folder
end

function ui_history --description 'Find an old command and put it on the command line'
    set -l line (history --null | cui search --title "Old commands" --unique --query "$argv" | string collect)
    test -n "$line"; and commandline -r -- $line
end

function ui_run --description 'Run a command or a function behind a spinner'
    if test (count $argv) -lt 2
        cui error 'ui_run needs a text and a command: ui_run "Build" make all'
        return 2
    end
    set -l text $argv[1]
    set -e argv[1]
    if functions -q $argv[1]
        # Only a fish can run a function, so a second one gets its text.
        set -l code (functions $argv[1] | string collect)
        cui spin $text -- fish -c 'eval $argv[1]; $argv[2..-1]' $code $argv
    else
        cui spin $text -- $argv
    end
end

function ui_menu --description 'Show a menu and run what is chosen: ui_menu Title Name command Name command'
    set -l title $argv[1]
    set -e argv[1]
    set -l names
    set -l commands
    while set -q argv[2]
        set -a names $argv[1]
        set -a commands $argv[2]
        set -e argv[1..2]
    end
    set -l choice (cui select --title $title --index -- $names); or return
    eval $commands[$choice]
end
# --show
# On the terminal the output of a command becomes a table, or whatever "cui show" makes of it. In a pipe, in (...) and
# in a file it stays as it is, and the exit code is always the one of the command.
# --keys
# Ctrl+R finds an old command, Alt+C goes to a folder, Alt+T is Enter with "| cui show" at the end of the line.
function _cui_history_key
    set -l line (history --null | cui search --title "Old commands" --unique --query (commandline | string collect) | string collect)
    test -n "$line"; and commandline -r -- $line
    commandline -f repaint
end
function _cui_folder_key
    ui_cd
    commandline -f repaint
end
function _cui_show_key
    set -l line (commandline | string collect)
    if string match -qr '\S' -- $line; and not string match -q '*| cui show' -- $line
        commandline -a ' | cui show'
        # Only a line that is whole keeps the words: not "echo one;", and not a text without its second quote. A fish before 3.4 cannot say it.
        set -l unknown (commandline --is-valid 2>&1); or test -n "$unknown"; or commandline -r -- $line
    end
    # As after Enter, the next line is typed again and not a row of commands of the vi mode.
    string match -qr 'vi|hybrid' -- "$fish_key_bindings"; and set fish_bind_mode insert
    commandline -f execute
end
bind \cr _cui_history_key
bind \ec _cui_folder_key
bind \et _cui_show_key
# The vi mode has keys of its own for the time when somebody types.
bind -M insert \cr _cui_history_key
bind -M insert \ec _cui_folder_key
bind -M insert \et _cui_show_key
