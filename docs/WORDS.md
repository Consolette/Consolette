# The words of the library

Consolette speaks English. Every text that it shows by itself can be changed, and a program can bring another language. Your own texts never change.

```csharp
UI.Words["move"] = "go";                                       // one text, in every language
UI.Words.Add("es", new() { ["choose"] = "elegir" });           // a language: only what is in the list changes
UI.Language = "es";                                            // or "auto" for the language of the user
```

The English text is the key. `{0}` and `{1}` are values, and they can stand in another order. The word for a number has its forms in the same place: `"y {0} {0|fila|filas} más"`. Which form is right is known for many languages, for another one give a function as the last parameter of `Add`.

A list with commas, such as the months, needs the same number of names. `MMMM yyyy` and the like are the formats of dates. Answers that people type, such as `yes` and `tomorrow`, are understood in both languages.

## All texts

```text
"{0}" can be two days. Please type {1} or {2}
"{0}" can be two numbers. Please type {1} or {2}
"{0}" cannot be chosen: {1}.
"{0}" could not begin: {1}
"{0}" does not exist any more
"{0}" has no command "{1}".
"{0}" has no items to choose from.
"{0}" has no option {1}.
"{0}" has no rows to choose from.
"{0}" is a batch file, and it cannot get a text with several lines
"{0}" is a file, not a folder.
"{0}" is a folder, not a file.
"{0}" is a link that leads nowhere
"{0}" is not one of the names. These are similar.
"{0}" is not possible here.
"{0}" is one word too many.
"{0}" needs a command.
"{0}" takes no "{1}".
(choose)
(empty)
(no data)
(no fields)
(no text)
(none)
(nothing to choose)
(nothing)
(on)
(open)
({0} or {1})
({0} or {1}, Enter is {2})
({0} seconds)
+{0} more
--completion needs the name of a shell.
--{0} needs a name and a value: name=value, not "{1}".
--{0} needs a name and a value: name=value.
... {0} more, type the beginning of a name
1 day
1 item
1 line
1 new line
1 new row
1 value
1 value: {0}
A new name is possible too.
A secret text is not copied
A text with spaces needs quotes.
AM or PM
All places are taken. Please try again later.
An AI agent starts this command by itself. Its list of servers needs this:
Arguments
At least {0}, please
At most {0} can be chosen, not {1}.
Back to the whole picture
Cancelled
Changed
Commands
Copy it
Ctrl
Ctrl+C ends it.
Ctrl+D ends the text.
Ctrl+T hides it
Ctrl+T shows it
Ctrl+V has the text, the clipboard does not
Ctrl+Z and Enter end the text.
Details
Did you mean {0}?
Done
Done. It wrote nothing.
Down
Drawing
Drives
End
Enter
Enter keeps the old one
Enter takes what is shown.
Enter tries again
Error
Esc again throws the text away
Everybody with this address can come in. What they type is not encrypted, so use it only in a network that you trust.
Examples
Exit code {0}
Exit code {0}: {1}
Exit codes
File
Files
Folder
For example {0} and {1} more.
For example {0}.
From
Help: {0} --help
Home
Hues
Info
It comes from the variable {0}.
It wrote {0} characters more, which are not here.
Jan, Feb, Mar, Apr, May, Jun, Jul, Aug, Sep, Oct, Nov, Dec
January, February, March, April, May, June, July, August, September, October, November, December
Keyboard
Keys
Keys for the program. The first button of this page changes to simple text for a screen reader.
Kind
Leaves the shell
Left
Like {0}.
Limit
Link to
MMM d
MMMM yyyy
Many commands in a row:
Mo, Tu, We, Th, Fr, Sa, Su
Mon, Tue, Wed, Thu, Fri, Sat, Sun
Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday
More about a command:
More keys
Names
Next
No
No changes
No folders in this folder
No older answer has "{0}"
No {0} in this folder
Nobody has pressed a key for a long time, so the program has ended.
Nothing found
Nothing matches "{0}"
Nothing matches "{0}".
Offers only the commands that change nothing
Offers the commands to AI agents as tools
Only the line ends are different.
Only {0} can be chosen.
Open the whole address that the server shows.
Options
Options of every command
Others
Page {0} of {1}: {2}
Palette
Password
Perhaps this answers it: {0}
PgDn
PgUp
Picture
Please answer yes or no.
Please check the answers
Please choose 1 to {0}
Please choose a day from {0} to {1}
Please choose a file
Please choose a folder
Please choose a number from {0} to {1}
Please choose a time from {0} to {1}
Please choose a time in steps of {0} minutes, for example {1} or {2}
Please choose a whole number
Please choose at least one
Please choose at least {0}
Please choose at least {0} days
Please choose at most {0} days
Please choose one day
Please choose {0} or less
Please choose {0} or more
Please choose {0} or {1}
Please type a date and a time like 2026-12-28 14:30.
Please type a date like 2026-12-28
Please type a date like 2026-12-28, or +3 for three days later
Please type a duration like 90s, 15m or 1h 30m
Please type a name like "orange" or a value like "#ff9e3d"
Please type a number
Please type a number from {0} to {1}
Please type a number that is not below 0
Please type a number.
Please type a time like 14:30
Please type a time like 14:30.
Please type a value of the kind {0}
Please type a whole number
Please type all of it, like {0}
Please type an ID like 0f8fad5b-d9cb-469f-a165-70867728950e
Please type an IP address like 192.168.1.10
Please type it once more
Please type one character
Please type one of these: {0}
Please type something
Please type the password
Please type yes or no
Please type {0}
Please type {0} or less
Please type {0} or more
Please use one of these: {0}.
Please use the name of a row.
Please write a name like "orange" or a value like "#ff9e3d".
Please write a number from {0} to {1}.
Please write two dates like 2026-12-28 2026-12-31.
Please write two numbers with a space between them.
Please write {0} or {1}.
Please write {0}=on or {1}=off.
Possible: {0}
Press Backspace to see more
Press Backspace to see more items
Press Esc to see all rows
Press any key to go on
Question
Right
Shift
Show such messages on the desktop too
Show the help
Shows the commands
Simple text for a screen reader
Size
Space
Start
Start again
Submit
Tab completion:
The answer "{0}" to {1} is not possible.
The answer to {0} is not possible.
The answers to {0} are not complete.
The check was cancelled
The command is wrong or incomplete
The connection is lost. The page tries again.
The connection was lost for too long, so the program has ended.
The default of {0} is not possible.
The drives
The editor "{0}" does not start
The editor "{0}" ended with an error, so the text is as before
The first possible day is {0}
The items are not here yet
The items could not be loaded: {0}
The last possible day is {0}
The page and the server do not understand each other. Load the page again.
The program has a text for the clipboard.
The program has ended with an error.
The program has ended.
The program of somebody who has gone still runs. UI.Serve(token => …) tells it when to end.
The request was stopped
The server does not answer.
The server has ended.
The text is 1 character too long
The text is {0} characters too long
The two are not the same. Type both again.
Theme
Then it has these tools:
There are no commands that it can use.
There is no completion for "{0}".
There is no file "{0}".
There is no folder "{0}"
There is no folder "{0}".
There is no program "{0}"
There is no such page.
There is no {0} "{1}".
There is nothing that can be chosen
There is nothing to choose
There is nothing to choose from
There is nothing to choose from.
There is one word too many.
These are missing: {0}
This address is not complete or not the newest one. Open the whole address that the server shows.
This folder is empty
This number is too big
This number is too small
This text is too large for one paste.
Tip
Total
Type a date and a time like 2026-12-28 14:30.
Type a date like 2026-12-28.
Type a name like orange or a value like #ff9e3d.
Type a name or a number.
Type a number from {0} to {1}.
Type a path.
Type a time like 14:30.
Type help to see the commands, and exit to leave.
Type names or numbers in the new order with commas between them. The others follow.
Type names or numbers with commas between them.
Type names with on or off, for example name=off, and commas between them.
Type two dates like 2026-12-28 2026-12-31.
Type two numbers with a space between them, from {0} to {1}.
Type {0} or {1}.
Type {0} to say yes, or nothing to say no.
Type {0}.
Up
Usage
Warning
Working
Write the data as JSON
Yes
Your answer
a color like orange or #ff8800
a date like 2027-03-31
a date or +3
a duration like 90s, 5m or 1h30m
a name or #hex
a number
a time like 18:30
a whole number
a whole number from 0 to 255
add
again
all
all details
all keys
all off
an address like https://example.com
an id like 3f2504e0-4f89-41d3-9a0c-0305e82c3301
and 1 more row
and {0} more
and {0} more rows
another text
answer
arrows
asked for if it is missing
at most {0}
back
can be repeated
cancel
cancelled
caused by
change
change unknown
changes nothing
checking
choose
choose all visible rows
choose at once
chosen
close
close all
closed
closed, {0} inside
code {0}
column
columns
columns {0}–{1} of {2}
command
copy
could not be taken back: {0}
cut
d MMM
d MMM yyyy
day
days
ddd, d MMM yyyy
details
did not run
done
done:
down
down {0}%
editor
end search
error:
failed
failed:
faster
file
filter
filter:
find a command
first day
first, last
folder
follow
following
from {0}
from {0} to {1}
go on
go there
half a page
headings
hide it
hours
in {0}
info:
it cannot be read
key {0}
last day
left
left/right
letter
like 2026-12-28
loading
mark
mark all rows
marked
menu
middle
min
minutes
month
move
near {0}
needed
new
new line
new lines
new rows
next
next field
next page
next part
next try in {0} s: {1}
next, previous
next, previous heading
no
no answer
no answer in time
no change
no data
no items
no lines yet
no permission
no value
no values
not found
not possible
not possible on a {0}
not possible: {0}
nothing
nothing to choose
now
of January, of February, of March, of April, of May, of June, of July, of August, of September, of October, of November, of December
of {0}
off
ok
older
on
once more
one letter
one line
one page
open
open all
open all below
options
or
or the variable {0}
original size
other end
page {0} of {1}
paused
paused:
previous
put down
right
run
running:
say all of it again
search
search:
sec
seconds
send
show all
show it
show more
sideways
size
skipped
skipped:
skipped: {0}
some chosen
some on
sort
sort by {0}
sorted by
start
start, end
stopped
stopped at {0}%
stopped:
stopping
switch
tab
take
taken
taken back
taking back
text to look for
the lower one
the upper one
there is no such file
there is no such folder
this folder
time is up
to
to filter
today
tomorrow
too long
try {0} of {1}
type
type to search
type {0} to say yes
up
up to {0}
up {0}%
up/down
waiting
waiting:
warning:
week
with commas between them
without it: {0}
words to look for
working
wrap long lines
year-month-day
year-month-day hour:minute
yes
yes or no
yesterday
{0} ({1} to {2})
{0} 1 more row
{0} at {1}
{0} cannot be "{1}".
{0} cannot be "{1}": {2}
{0} chosen
{0} days
{0} done
{0} ended with code {1}
{0} failed
{0} is missing.
{0} is not correct.
{0} items
{0} left
{0} lines
{0} lines became one
{0} marked
{0} more above
{0} more below
{0} must be from {1} to {2}, not "{3}".
{0} must be from {1} to {2}.
{0} needs a value: {1} <{2}>
{0} needs an answer, but the input has ended.
{0} needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.
{0} needs at least {1}.
{0} needs {1}, not "{2}".
{0} needs {1}.
{0} new lines
{0} new rows
{0} of {1}
{0} of {1} chosen
{0} of {1} columns
{0} of {1} from {2}
{0} of {1} on
{0} of {1} {2}
{0} on 1 day
{0} on {1} days
{0} paused
{0} points, across from {1} to {2}, up from {3} to {4}
{0} rows copied
{0} running
{0} skipped
{0} stopped
{0} takes no value.
{0} takes one value.
{0} to {1}
{0} values
{0} values, lowest {1}, highest {2}, last {3}
{0} values, middle {1}, 95 of 100 up to {2}
{0} waiting
{0} was cancelled
{0} with a warning
{0} x {1} pixels
{0} x {1} points
{0} {1} more rows
{0} {1}, not "{2}".
{0}: there is no file "{1}".
{0}: there is no file.
{0}: there is no folder "{1}".
{0}: there is no folder.
{0}nd try
{0}rd try
{0}st try
{0}th try
– of {0}
… more
… more levels
… {0} earlier texts are left out
… {0} lines
… {0} lines before
… {0} more
… {0} more done
… {0} more failed
… {0} more paused
… {0} more rows
… {0} more running
… {0} more skipped
… {0} more stopped
… {0} more waiting
… {0} more with a warning
… {0} more: {1}
↑ back
↓ {0} more
```
