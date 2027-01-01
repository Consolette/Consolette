# Changelog

What has changed for people who use Consolette, the newest version first. The versions follow [Semantic Versioning](https://semver.org).

`tools/release.sh` writes this file from the commit messages. What the next release will bring: `python3 tools/release_notes.py`.

## Next

Whole programs in the terminal, now with the mouse, in the browser, and for AI agents.

- **The mouse.** With `keys.Mouse()` people click buttons, rows, tabs and days, pull the line between two parts, mark and copy a text, and open a menu with the right button.
- **The browser.** `await UI.Serve(() => Shop.Run())` shows your program on a page, for several people at the same time, on a phone too. The program does not change.
- **Live tables.** A grid takes new rows while it is open and follows them. People mark rows and copy them into a spreadsheet.
- **Pictures with real pixels** in a full window, in terminals that can show them.
- **AI agents.** `.Mcp()` offers the commands of your program as tools, and `.Json()` gives them the data.
- **Any command, drawn.** `docker ps | cui show` makes a table of it, and `git diff | cui show` colors the changes.
- **Homebrew.** `brew install consolette/tap/cui` on macOS and Linux.
- **Five programs to copy**: [a chat, a dashboard, a setup, a deploy and a log](https://github.com/Consolette/Consolette/tree/main/samples/Programs), each in one file with fewer than 100 lines.

## 0.1.0 – 2026-12-29

### ⭐ New

- **picture**: read JPEG and GIF, and draw clearer edges ([6bc03fd](https://github.com/Consolette/Consolette/commit/6bc03fd))
- **tree**: open and close trees, JSON and objects with keys ([61ae668](https://github.com/Consolette/Consolette/commit/61ae668))
- **live**: show how long something takes ([9f8c0e8](https://github.com/Consolette/Consolette/commit/9f8c0e8))
- **live**: use your own icons for spinners ([31395d7](https://github.com/Consolette/Consolette/commit/31395d7))
- **site**: give the website a new look and a search ([ddcacf1](https://github.com/Consolette/Consolette/commit/ddcacf1))
- **words**: let a program bring its own words ([9945891](https://github.com/Consolette/Consolette/commit/9945891))
- **cli**: bring forms, tables and a pager to every shell ([d0d7521](https://github.com/Consolette/Consolette/commit/d0d7521))
- **log**: write logs into files and show every error ([fe5f3fe](https://github.com/Consolette/Consolette/commit/fe5f3fe))
- **layout**: use several working parts in one window ([0467262](https://github.com/Consolette/Consolette/commit/0467262))
- **input**: fill your own classes with a form ([fe2abc0](https://github.com/Consolette/Consolette/commit/fe2abc0))
- **input**: filter every list while typing ([8a8c01b](https://github.com/Consolette/Consolette/commit/8a8c01b))
- **showcase**: try every component while it runs ([284d3e0](https://github.com/Consolette/Consolette/commit/284d3e0))
- make your own components, questions and themes ([a463403](https://github.com/Consolette/Consolette/commit/a463403))
- **terminal**: find out what the terminal can do ([a2fbbd2](https://github.com/Consolette/Consolette/commit/a2fbbd2))
- **layer**: add dialogs, short messages and a command list ([873d859](https://github.com/Consolette/Consolette/commit/873d859))
- **grid**: move in large tables and long texts ([4e4734f](https://github.com/Consolette/Consolette/commit/4e4734f))
- **input**: ask for days, times, ranges, stars and colors ([0192cb4](https://github.com/Consolette/Consolette/commit/0192cb4))
- **input**: ask for files, folders and long texts ([2f211d9](https://github.com/Consolette/Consolette/commit/2f211d9))
- describe your own types once for all components ([30aed5a](https://github.com/Consolette/Consolette/commit/30aed5a))
- **app**: ask for values that are missing ([3130faf](https://github.com/Consolette/Consolette/commit/3130faf))
- **cli**: complete cui for zsh, bash, fish and PowerShell ([00c536b](https://github.com/Consolette/Consolette/commit/00c536b))
- **input**: give all questions the same methods ([deb60e6](https://github.com/Consolette/Consolette/commit/deb60e6))
- **live**: draw everything that moves with one engine ([93cf5c7](https://github.com/Consolette/Consolette/commit/93cf5c7))
- **code**: show code, JSON, changes, errors and Markdown ([6db344e](https://github.com/Consolette/Consolette/commit/6db344e))
- **layout**: add grids, full screens, pictures and QR codes ([b78facf](https://github.com/Consolette/Consolette/commit/b78facf))
- **site**: publish a new website with search and themes ([c85f714](https://github.com/Consolette/Consolette/commit/c85f714))
- **chart**: add lines, points, heat maps, gauges and more ([968d63c](https://github.com/Consolette/Consolette/commit/968d63c))
- **app**: build programs with commands and options ([9998b68](https://github.com/Consolette/Consolette/commit/9998b68))
- **cli**: add the command cui and richer trees ([7fbabe5](https://github.com/Consolette/Consolette/commit/7fbabe5))
- write everything in one fluent way ([cadf33d](https://github.com/Consolette/Consolette/commit/cadf33d))
- add rules, callouts, badges, key values and small charts ([b6f69a1](https://github.com/Consolette/Consolette/commit/b6f69a1))
- **core**: build all components on one base ([a634c44](https://github.com/Consolette/Consolette/commit/a634c44))
- **showcase**: color the code of the examples ([da3d12b](https://github.com/Consolette/Consolette/commit/da3d12b))
- **layout**: put any component into a pane ([ad36a94](https://github.com/Consolette/Consolette/commit/ad36a94))
- **core**: let buffers grow with their content ([55b5f2d](https://github.com/Consolette/Consolette/commit/55b5f2d))
- **text**: build a line from colored parts ([face75f](https://github.com/Consolette/Consolette/commit/face75f))
- **input**: ask every question with one call ([b88b927](https://github.com/Consolette/Consolette/commit/b88b927))
- **core**: give all components one interface ([c6b8798](https://github.com/Consolette/Consolette/commit/c6b8798))
- **showcase**: scroll long lists and show the code of an example ([c3fab5e](https://github.com/Consolette/Consolette/commit/c3fab5e))
- **table**: group rows and show totals ([95d2042](https://github.com/Consolette/Consolette/commit/95d2042))
- **showcase**: use every question inside the showcase ([86ca778](https://github.com/Consolette/Consolette/commit/86ca778))
- **showcase**: show the catalog in the terminal ([1e10fb0](https://github.com/Consolette/Consolette/commit/1e10fb0))
- **site**: make a website from the examples ([d77f5b5](https://github.com/Consolette/Consolette/commit/d77f5b5))
- **style**: add styles for trees, charts, bars and spinners ([4cfe939](https://github.com/Consolette/Consolette/commit/4cfe939))
- **table**: take a list of objects directly ([872889a](https://github.com/Consolette/Consolette/commit/872889a))
- **table**: add 23 styles and more themes ([1fc5a70](https://github.com/Consolette/Consolette/commit/1fc5a70))
- **showcase**: add a menu, more pages and short guides ([6bb1242](https://github.com/Consolette/Consolette/commit/6bb1242))
- give the most common things one line of code ([80d7b4a](https://github.com/Consolette/Consolette/commit/80d7b4a))
- **bindings**: prepare bindings for other languages ([f63e486](https://github.com/Consolette/Consolette/commit/f63e486))
- **showcase**: show questions and progress ([18c9456](https://github.com/Consolette/Consolette/commit/18c9456))
- **layout**: add panes, tabs and forms ([bbc0a79](https://github.com/Consolette/Consolette/commit/bbc0a79))
- **progress**: add progress bars, spinners and states ([bf2762e](https://github.com/Consolette/Consolette/commit/bf2762e))
- **input**: ask for text, numbers, choices and yes or no ([341e005](https://github.com/Consolette/Consolette/commit/341e005))
- **live**: redraw a part of the screen in place ([b09af58](https://github.com/Consolette/Consolette/commit/b09af58))
- **chart**: add trees, bar charts and share charts ([3afd99a](https://github.com/Consolette/Consolette/commit/3afd99a))
- **table**: add tables with frames, alignment and wrapping ([8ef457f](https://github.com/Consolette/Consolette/commit/8ef457f))
- **text**: wrap and align styled text ([6955976](https://github.com/Consolette/Consolette/commit/6955976))
- **theme**: add themes with colors and signs ([873fcaf](https://github.com/Consolette/Consolette/commit/873fcaf))
- **core**: draw into a buffer and write only what has changed ([e43a246](https://github.com/Consolette/Consolette/commit/e43a246))

### 🐛 Fixed

- **site**: keep the bar whole in every window and with every font ([a90d60c](https://github.com/Consolette/Consolette/commit/a90d60c))
- **showcase**: play moving examples at their real speed ([0b5d5d3](https://github.com/Consolette/Consolette/commit/0b5d5d3))
- **live**: keep the text of the shell whole after ctrl z and fg ([356ff54](https://github.com/Consolette/Consolette/commit/356ff54))
- **live**: show the first row in a very low window ([d35f08e](https://github.com/Consolette/Consolette/commit/d35f08e))
- **input**: put the knob of a switch in the middle ([892df2f](https://github.com/Consolette/Consolette/commit/892df2f))
- **live**: replace the picture after ctrl c in zsh ([45cea2a](https://github.com/Consolette/Consolette/commit/45cea2a))
- take the version of the library from the package ([0f35060](https://github.com/Consolette/Consolette/commit/0f35060))
- **site**: show the keys for a finger only on a touch screen ([b1a9c4d](https://github.com/Consolette/Consolette/commit/b1a9c4d))
- **site**: offer only widths that have room on the start page ([fd899d5](https://github.com/Consolette/Consolette/commit/fd899d5))
- **live**: keep the window whole after fg ([111652b](https://github.com/Consolette/Consolette/commit/111652b))
- **live**: give a program behind a spinner its line ([dd2ddfd](https://github.com/Consolette/Consolette/commit/dd2ddfd))
- say nothing about breaks in the first release ([1c51391](https://github.com/Consolette/Consolette/commit/1c51391))
- **live**: let a program behind a spinner get its Enter key ([fcfc0ce](https://github.com/Consolette/Consolette/commit/fcfc0ce))
- **cli**: end scripts with Ctrl+C and read answers from files ([f4d37b1](https://github.com/Consolette/Consolette/commit/f4d37b1))
- **live**: repair a crash of busy windows and many details ([c745704](https://github.com/Consolette/Consolette/commit/c745704))
- **text**: treat null as nothing and move titles ([645df93](https://github.com/Consolette/Consolette/commit/645df93))
- **site**: draw bars as wide as they are ([130ec2b](https://github.com/Consolette/Consolette/commit/130ec2b))
- **core**: keep the meaning of signs without Unicode ([05ebe3d](https://github.com/Consolette/Consolette/commit/05ebe3d))
- **input**: let one question have the keys at a time ([f30d5ad](https://github.com/Consolette/Consolette/commit/f30d5ad))
- **cli**: keep exit codes and secrets safe ([1a7b5d8](https://github.com/Consolette/Consolette/commit/1a7b5d8))
- repair what a review of the whole library found ([14f6e36](https://github.com/Consolette/Consolette/commit/14f6e36))
- **core**: draw without flicker and keep long texts whole ([bd9f688](https://github.com/Consolette/Consolette/commit/bd9f688))
- **input**: follow the size of the window in every field ([bd234f5](https://github.com/Consolette/Consolette/commit/bd234f5))
- **input**: use only the rows that a question needs ([91690f3](https://github.com/Consolette/Consolette/commit/91690f3))
- **table**: close every border and join the lines ([542231b](https://github.com/Consolette/Consolette/commit/542231b))
- **core**: keep the output below the prompt ([1ba8ced](https://github.com/Consolette/Consolette/commit/1ba8ced))
- **live**: give the terminal back at the end of a program ([c22e3cf](https://github.com/Consolette/Consolette/commit/c22e3cf))

### ⚡ Faster and smaller

- let a native program carry only what it uses ([c75417d](https://github.com/Consolette/Consolette/commit/c75417d))
- show the first table of a program sooner ([955f565](https://github.com/Consolette/Consolette/commit/955f565))
- **text**: break long texts four times faster ([742a1c0](https://github.com/Consolette/Consolette/commit/742a1c0))
- start programs faster ([de4016d](https://github.com/Consolette/Consolette/commit/de4016d))
- draw tables three and bar charts five times faster ([4cc6d00](https://github.com/Consolette/Consolette/commit/4cc6d00))
- **table**: draw large tables faster ([ea1ea70](https://github.com/Consolette/Consolette/commit/ea1ea70))

### 📚 Documents

- install the library with dotnet add package ([72cde96](https://github.com/Consolette/Consolette/commit/72cde96))
- say the right number of themes in the package ([7d153f8](https://github.com/Consolette/Consolette/commit/7d153f8))
- correct how long the first output of a program takes ([dadbbee](https://github.com/Consolette/Consolette/commit/dadbbee))
- use English names in examples, tests and documents ([e619a33](https://github.com/Consolette/Consolette/commit/e619a33))
- add forms for bugs, ideas and pages ([6aa7d1f](https://github.com/Consolette/Consolette/commit/6aa7d1f))
- make the README short and move the examples to a guide ([0a9229a](https://github.com/Consolette/Consolette/commit/0a9229a))
- write down the rules for everyone who changes the code ([3ecba88](https://github.com/Consolette/Consolette/commit/3ecba88))
- describe every public method in the editor ([244e3f6](https://github.com/Consolette/Consolette/commit/244e3f6))
- show pictures in the README ([e965927](https://github.com/Consolette/Consolette/commit/e965927))
- **showcase**: show guides with real output and honest numbers ([265933d](https://github.com/Consolette/Consolette/commit/265933d))
- describe the library in the README ([eeb6697](https://github.com/Consolette/Consolette/commit/eeb6697))

🔧 And 17 changes inside of the project: tests, builds and tidying up.
