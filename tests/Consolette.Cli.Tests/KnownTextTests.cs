using System.Text;
using System.Text.RegularExpressions;
using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>What <c>cui show</c> knows, with the output of real programs. A wrong table is worse than none, so most texts here stay as they are.</summary>
public class KnownTextTests
{
    /// <summary>"table: NAME|SIZE", "json", "patch", or "text" for everything that stays as it is.</summary>
    private static string Kind(string text, int width = 120, bool isTable = false) => KnownText.Find(text, width, isTable) switch
    {
        null => "text",
        JsonView => "json",
        DiffView => "patch",
        { } table => "table: " + string.Join('|', Names(table.ToText(width))),
    };

    // The names stand with two spaces between them, and a line below.
    private static IEnumerable<string> Names(string shown) => Regex.Split(shown.Split('\n')[0].Trim(), " {2,}");

    private static string FirstLine(string text) => text.TrimStart('\n', '\ufeff').Split('\n')[0];

    public static TheoryData<string, string, string> Tables => new()
    {
        { "df of macOS", """
            Filesystem       Size   Used  Avail Capacity iused ifree %iused  Mounted on
            /dev/disk3s1s1  926Gi   13Gi  620Gi     3%    493k  4.3G    0%   /
            devfs           221Ki  221Ki    0Bi   100%     791     0  100%   /dev
            """, "Filesystem|Size|Used|Avail|Capacity|iused|ifree|%iused|Mounted on" },
        { "df of Linux", """
            Filesystem     1K-blocks     Used Available Use% Mounted on
            tmpfs            1609252     2032   1607220   1% /run
            /dev/sda2      479079112 61215484 393454144  14% /
            """, "Filesystem|1K-blocks|Used|Available|Use%|Mounted on" },
        { "ps", """
              PID TTY           TIME CMD
            10899 ttys002    0:00.07 /bin/zsh -l
            10967 ttys002    0:16.24 dotnet run --project samples
            """, "PID|TTY|TIME|CMD" },
        { "ps aux", """
            USER        PID  %CPU %MEM      VSZ    RSS   TT  STAT STARTED      TIME COMMAND
            ann         724  27.2  0.9 48941568 288016   ??  S     8:48AM 115:24.30 /usr/bin/edit
            root        145   1.9  0.1 48885881  17984   ??  Ss    8:45AM   2:07.51 /usr/libexec/opendirectoryd
            """, "USER|PID|%CPU|%MEM|VSZ|RSS|TT|STAT|STARTED|TIME|COMMAND" },
        { "lsof", """
            COMMAND   PID USER   FD   TYPE DEVICE SIZE/OFF     NODE NAME
            zsh     10899 ann   cwd    DIR   1,17      896 21825147 /home/ann
            zsh     10899 ann   txt    REG   1,17  2045440 21825148 /bin/zsh
            """, "COMMAND|PID|USER|FD|TYPE|DEVICE|SIZE/OFF|NODE|NAME" },
        { "lsblk", """
            NAME   MAJ:MIN RM   SIZE RO TYPE MOUNTPOINTS
            sda      8:0    0 465.8G  0 disk
            ├─sda1   8:1    0     1G  0 part /boot/efi
            └─sda2   8:2    0 464.7G  0 part /
            """, "NAME|MAJ:MIN|RM|SIZE|RO|TYPE|MOUNTPOINTS" },
        { "free -h", """
                           total        used        free      shared  buff/cache   available
            Mem:            15Gi       4.2Gi       6.1Gi       312Mi       5.3Gi        11Gi
            Swap:          4.0Gi          0B       4.0Gi
            """, "total|used|free|shared|buff/cache|available" },
        { "docker ps", """
            CONTAINER ID   IMAGE          COMMAND                  CREATED        STATUS        PORTS                    NAMES
            4f1a2b3c4d5e   nginx:1.27     "/docker-entrypoint.…"   2 hours ago    Up 2 hours    0.0.0.0:8080->80/tcp     web
            9a8b7c6d5e4f   postgres:17    "docker-entrypoint.s…"   3 days ago     Up 3 days                              db
            """, "CONTAINER ID|IMAGE|COMMAND|CREATED|STATUS|PORTS|NAMES" },
        { "docker images", """
            REPOSITORY   TAG       IMAGE ID       CREATED       SIZE
            postgres     17        f49abb9855df   2 weeks ago   438MB
            nginx        1.27      a830707172e8   3 weeks ago   192MB
            """, "REPOSITORY|TAG|IMAGE ID|CREATED|SIZE" },
        { "docker volume ls", """
            DRIVER    VOLUME NAME
            local     data
            local     pictures
            """, "DRIVER|VOLUME NAME" },
        { "kubectl get pods", """
            NAME                    READY   STATUS             RESTARTS       AGE
            web-5d8f7c9b6d-2xkqv    1/1     Running            0              3d4h
            mail-7c6b5d4f9-8hjzp    0/1     CrashLoopBackOff   12 (2m ago)    41m
            """, "NAME|READY|STATUS|RESTARTS|AGE" },
        { "helm list", "NAME\tNAMESPACE\tREVISION\tSTATUS  \tCHART       \tAPP VERSION\nweb \tdefault  \t3       \tdeployed\tnginx-18.2.4\t1.27.2     \n",
            "NAME|NAMESPACE|REVISION|STATUS|CHART|APP VERSION" },
        { "launchctl list", "PID\tStatus\tLabel\n-\t0\tcom.example.clock\n1566\t0\tcom.example.mail\n", "PID|Status|Label" },
        { "ss -tln", """
            State   Recv-Q  Send-Q   Local Address:Port    Peer Address:Port  Process
            LISTEN  0       4096     127.0.0.1:5432        0.0.0.0:*
            LISTEN  0       511      0.0.0.0:80            0.0.0.0:*
            """, "State|Recv-Q|Send-Q|Local Address:Port|Peer Address:Port|Process" },
        { "npm outdated", """
            Package  Current  Wanted   Latest  Location           Depended by
            react     19.1.0  19.1.1   19.2.3  node_modules/react  web
            vite       7.1.0  7.1.12    7.3.0  node_modules/vite   web
            """, "Package|Current|Wanted|Latest|Location|Depended by" },
        { "brew services list", """
            Name       Status  User File
            nginx      started ann  ~/Library/LaunchAgents/nginx.plist
            postgresql none
            """, "Name|Status|User|File" },
        { "sqlite3 with names", """
            id  name
            --  ----
            1   Ann
            2   Evan
            """, "id|name" },
        { "winget list", """
            Name               Id           Version   Available  Source
            ------------------------------------------------------------
            7-Zip 24.08 (x64)  7zip.7zip    24.08     25.01      winget
            Git                Git.Git      2.51.0               winget
            """, "Name|Id|Version|Available|Source" },
        { "dotnet tool list", """
            Package Id      Version      Commands
            --------------------------------------
            dotnet-ef       10.0.1       dotnet-ef
            """, "Package Id|Version|Commands" },
        { "tasklist", """

            Image Name                     PID Session Name        Session#    Mem Usage
            ========================= ======== ================ =========== ============
            System Idle Process              0 Services                   0          8 K
            System                           4 Services                   0      2,652 K
            """, "Image Name|PID|Session Name|Session#|Mem Usage" },
        { "PowerShell", """

             NPM(K)    PM(M)      WS(M)     CPU(s)      Id  SI ProcessName
             ------    -----      -----     ------      --  -- -----------
                 12     3.21      10.40       0.05    1234   1 bash
                 48    61.07      88.12       4.71    2210   1 pwsh

            """, "NPM(K)|PM(M)|WS(M)|CPU(s)|Id|SI|ProcessName" },
        { "CSV", "name,town\nAnn,London\nEvan,Leeds\n", "name|town" },
        { "CSV with one row", "name,town\nAnn,London", "name|town" },
        { "CSV of a spreadsheet", "\ufeffname;price ($)\r\n\"Tea; green\";4,50\r\nCoffee;7,20\r\n", "name|price ($)" },
        { "CSV with years", "town,2025,2026\nLondon,12,14\nLeeds,7,9\n", "town|2025|2026" },
        { "CSV with quarters", "town,Q1 2026,Q2 2026\nLondon,12,14\n", "town|Q1 2026|Q2 2026" },
        { "CSV with numbers of the rows", ",name,town\n0,Ann,London\n1,Evan,Leeds\n", "name|town" },
        { "a list in JSON", """[{"name": "Ann", "town": "London"}, {"name": "Evan", "tags": ["new", "admin"]}]""", "name|town|tags" },
        { "things in JSON, one in every line", "{\"name\":\"web\",\"state\":\"running\"}\n{\"name\":\"db\",\"state\":\"exited\"}\n", "name|state" },
    };

    [Theory]
    [MemberData(nameof(Tables))]
    public void The_output_of_a_program_with_names_becomes_a_table(string program, string text, string names)
    {
        Assert.Equal((program, "table: " + names), (program, Kind(text)));
        Assert.True(KnownText.MayBegin(FirstLine(text)), "Nobody would wait for the rest of " + program);
    }

    [Fact]
    public void Several_tables_stay_several()
    {
        const string All = """
            NAME                       READY   STATUS    RESTARTS   AGE
            pod/web-5d8f7c9b6d-2xkqv   1/1     Running   0          3d4h

            NAME                 TYPE        CLUSTER-IP    EXTERNAL-IP   PORT(S)   AGE
            service/kubernetes   ClusterIP   10.96.0.1     <none>        443/TCP   9d
            """;
        Assert.Equal("""
            NAME                      READY  STATUS   RESTARTS  AGE
            ────────────────────────────────────────────────────────
            pod/web-5d8f7c9b6d-2xkqv  1/1    Running         0  3d4h

            NAME                TYPE       CLUSTER-IP  EXTERNAL-IP  PORT(S)  AGE
            ────────────────────────────────────────────────────────────────────
            service/kubernetes  ClusterIP  10.96.0.1   <none>       443/TCP  9d
            """, KnownText.Find(All, 100)!.ToText(100).TrimEnd());
        Assert.Equal("text", Kind(All + "\n\n2 kinds of things"));
    }

    [Fact]
    public void A_line_below_the_names_is_no_row() => Assert.Equal("""
        id  name
        ────────
         1  Ann
         2  Evan
        """, KnownText.Find("id  name\n--  ----\n1   Ann\n2   Evan\n", 80)!.ToText(80).TrimEnd());

    [Theory]
    // Every line has something like columns, but none has the names.
    [InlineData("""
         12K	docs
        4.2M	src
        """)]
    [InlineData("""
        ProductName:		macOS
        ProductVersion:		27.3
        BuildVersion:		26D123
        """)]
    [InlineData("""
        * main     4f7b1bc feat(input): mark, copy and cut a part
          feat/abc 24c92f0 fix(live): go on below the text
        """)]
    [InlineData("""
        /home/ann/project         4f7b1bc [main]
        /home/ann/project/second  24c92f0 [feat/second]
        """)]
    [InlineData("""
         README.md         |  12 ++++++------
         src/Program.cs    |   4 ++--
         2 files changed, 8 insertions(+), 8 deletions(-)
        """)]
    [InlineData("""
        ann       ttys002                         Wed Dec 30 20:10   still logged in
        ann       console                         Wed Dec 30 08:46   still logged in
        """)]
    [InlineData("""
        README.md:     Markdown text, ASCII text
        CHANGELOG.md:  ASCII text
        """)]
    [InlineData("""
        total 48
        -rw-r--r--  1 ann  staff   8493 Dec 30 09:12 README.md
        drwxr-xr-x  9 ann  staff    288 Dec 30 09:12 src
        """)]
    [InlineData("""
        -rw-r--r--  1 ann  staff   8493 Dec 30 09:12 README.md
        drwxr-xr-x  9 ann  staff    288 Dec 30 09:12 src
        """)]
    [InlineData("""
              126  Ann
               14  Evan
        """)]
    [InlineData("origin\thttps://example.com/one.git (fetch)\norigin\thttps://example.com/one.git (push)\n")]
    [InlineData("completed\tsuccess\tfix the table\tBuild\tmain\tpush\t1234\t2m\ncompleted\tfailure\tadd a chart\tBuild\tmain\tpush\t1233\t3m\n")]
    // Names with other lines around them.
    [InlineData("""
        22:48  up 14:02, 3 users, load averages: 3.21 4.55 5.02
        USER     TTY      FROM    LOGIN@  IDLE WHAT
        ann      console  -       8:46    14:01 -
        """)]
    [InlineData("""
                      disk0       cpu    load average
            KB/t  tps  MB/s  us sy id   1m   5m   15m
           21.42  118  2.47   9  4 87  3.21 4.55 5.02
        """)]
    [InlineData("""
        Routing tables

        Internet:
        Destination        Gateway            Flags               Netif Expire
        default            192.168.1.1        UGScg                 en0
        """)]
    [InlineData("""
          UNIT                       LOAD   ACTIVE SUB     DESCRIPTION
          cron.service               loaded active running Regular background program

        LOAD   = Reflects whether the unit definition was properly loaded.

        1 loaded units listed.
        """)]
    [InlineData("""
        procs -----------memory---------- ---swap-- -----io---- -system-- ------cpu-----
         r  b   swpd   free   buff  cache   si   so    bi    bo   in   cs us sy id wa st
         1  0      0 612345  12345 345678    0    0     5    12   30   50  1  1 98  0  0
        """)]
    // Facts, and values without names.
    [InlineData("Name  Ann\nTown  London\n")]
    [InlineData("Host  apple\nPort  8080\n")]
    [InlineData("Ann|London\nEvan|Leeds\n")]
    [InlineData("root:x:0:0:root:/root:/bin/bash\nann:x:1000:1000:Ann:/home/ann:/bin/zsh\n")]
    [InlineData("LANG=\"en_US.UTF-8\"\nLC_ALL=\n")]
    [InlineData("10.0.100 [/usr/share/dotnet/sdk]\n10.0.101 [/usr/share/dotnet/sdk]\n")]
    // Names without rows, one word, nothing.
    [InlineData("NAME   READY   STATUS\n")]
    [InlineData("CONTAINER ID   IMAGE     COMMAND   CREATED   STATUS    PORTS     NAMES")]
    [InlineData("name,town\n")]
    [InlineData("hello")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("\"a text\"")]
    [InlineData("")]
    [InlineData("\n\n")]
    // Sentences and code.
    [InlineData("Hello Ann, how are you\nthank you, very good\n")]
    [InlineData("Hello all, this is\na text, with commas\nand more")]
    [InlineData("foo(a,b)\nbar(c,d)\n")]
    [InlineData("int[] a = [1, 2];\nint[] b = [3, 4];\n")]
    [InlineData("name,load\napi,41\nworker\n")]
    [InlineData("Usage:  tool [options]\n\nOptions:\n  -a  All of them\n  -b  Only some\n")]
    [InlineData("2026-12-30 09:12:01 INFO  started\n2026-12-30 09:12:02 WARN  slow answer\n")]
    // Almost JSON: what the picture would leave out or change has to stay.
    [InlineData("[12:30] started\n[12:31] done\n")]
    [InlineData("{ // my settings\n  \"theme\": \"Nord\"\n}")]
    [InlineData("{\"theme\": \"Nord\",}")]
    [InlineData("{\"theme\": \"Nord\"")]
    [InlineData("{\"a\": 1}\ndone\n")]
    [InlineData("[main 4f7b1bc] add a table\n 1 file changed, 2 insertions(+)\n")]
    public void Everything_else_stays_as_it_is(string text) => Assert.Equal("text", Kind(text));

    [Theory]
    [InlineData("\u001b[1mNAME\u001b[0m   SIZE\nweb    12\n")] // it has its own colors
    [InlineData("name,town\nAnn,\0London\n")] // it is no text
    public void A_text_with_colors_or_without_letters_stays(string text) => Assert.Equal("text", Kind(text));

    [Fact]
    public void Two_columns_with_the_same_name_stay() =>
        Assert.Equal("text", Kind("NAME   SIZE   SIZE\nweb    12     13\n"));

    [Fact]
    public void A_file_that_is_called_table_needs_no_other_sign()
    {
        const string Tabs = "name\ttown\nAnn\tLondon\n";
        Assert.Equal("text", Kind(Tabs));
        Assert.Equal("table: name|town", Kind(Tabs, isTable: true));
        Assert.Equal("text", Kind("Ann\t42\nEvan\t43\n8\t9\n12\t13\n".Replace("Ann", "1"), isTable: true)); // no names at all
    }

    // ------------------------------------------------------------------ JSON

    [Theory]
    [InlineData("""{"name": "Ann", "town": {"name": "London"}}""")]
    [InlineData("""{"name": "Ann"}""")]
    [InlineData("""[{"name": "Ann", "town": {"name": "London"}}]""")]
    [InlineData("""[1, 2, 3]""")]
    [InlineData("""["Ann", "Evan"]""")]
    [InlineData("""[{}]""")]
    [InlineData("""[]""")]
    [InlineData("""{}""")]
    [InlineData("""[{"tags": [["a"], ["b"]]}]""")]
    [InlineData("{\"a\": {\"b\": 1}}\n{\"a\": {\"b\": 2}}\n")]
    public void Json_that_is_no_table_gets_colors(string text)
    {
        Assert.Equal("json", Kind(text));
        Assert.True(KnownText.MayBegin(FirstLine(text)));
    }

    [Fact]
    public void Things_in_many_lines_become_one_list() =>
        Assert.Equal("""[{"a":{"b":1}},{"a":{"b":2}}]""", string.Concat(KnownText.Find("{\"a\": {\"b\": 1}}\n{\"a\": {\"b\": 2}}\n", 80)!.ToText(80).Where(c => !char.IsWhiteSpace(c))));

    [Theory]
    [InlineData("[{\"name\":", "Open")]
    [InlineData("  {", "Open")]
    [InlineData("[1, 2", "Open")]
    [InlineData("{\"a\": 1}", "Whole")]
    [InlineData("{\"a\": 1}\n", "Whole")]
    [InlineData("[12:30] started", "None")]
    [InlineData("42", "None")]
    [InlineData("", "None")]
    public void The_beginning_of_json_is_known(string text, string part) => Assert.Equal(part, KnownText.JsonSoFar(Encoding.UTF8.GetBytes(text)).ToString());

    // ------------------------------------------------------------------ patches

    private const string Patch = """
        diff --git a/hello.txt b/hello.txt
        index 3b18e51..a042389 100644
        --- a/hello.txt
        +++ b/hello.txt
        @@ -1 +1 @@
        -hello Ann
        +hello Evan
        """;

    [Theory]
    [InlineData(Patch)]
    [InlineData("--- old.txt\t2026-12-29 10:00:00\n+++ new.txt\t2026-12-30 10:00:00\n@@ -1 +1 @@\n-hello Ann\n\\ No newline at end of file\n+hello Evan\n")]
    [InlineData("diff --git a/logo.png b/logo.png\nindex 3b18e51..a042389 100644\nBinary files a/logo.png and b/logo.png differ\n")]
    [InlineData("diff --git a/a.txt b/b.txt\nsimilarity index 90%\nrename from a.txt\nrename to b.txt\nindex 1..2 100644\n--- a/a.txt\n+++ b/b.txt\n@@ -1 +1 @@\n-a\n+b\n")]
    public void A_patch_is_shown_as_one(string text)
    {
        Assert.Equal("patch", Kind(text));
        Assert.True(KnownText.MayBegin(FirstLine(text)));
    }

    [Theory]
    [InlineData("commit 4f7b1bc\nAuthor: Ann <ann@example.com>\n\n    say hello to Evan\n\n" + Patch)] // the picture has no place for the message
    [InlineData("diff --git a/a.txt b/b.txt\nsimilarity index 100%\nrename from a.txt\nrename to b.txt\n")] // nor for a new name
    [InlineData("diff --git a/run.sh b/run.sh\nold mode 100644\nnew mode 100755\n")]
    [InlineData("Only in one: hello.txt\n" + Patch)]
    [InlineData(Patch + "\nOnly in one: hello.txt")]
    [InlineData(Patch + "\ndiff --git a/a.txt b/b.txt\nsimilarity index 100%\nrename from a.txt\nrename to b.txt\n")]
    [InlineData("--- a line of a text\nand another one\n")]
    public void What_a_patch_would_leave_out_stays(string text) => Assert.Equal("text", Kind(text));

    // ------------------------------------------------------------------ narrow windows

    private const string Disks = """
        Filesystem       Size   Used  Avail Capacity iused ifree %iused  Mounted on
        /dev/disk3s1s1  926Gi   13Gi  620Gi     3%    493k  4.3G    0%   /
        devfs           221Ki  221Ki    0Bi   100%     791     0  100%   /dev
        """;

    [Theory]
    [InlineData(200, "table")]
    [InlineData(80, "table")]
    [InlineData(60, "text")]
    [InlineData(20, "text")]
    [InlineData(1, "text")]
    public void Columns_stay_when_a_table_has_no_room(int width, string kind) => Assert.StartsWith(kind, Kind(Disks, width));

    [Theory]
    [InlineData(100, "table")]
    [InlineData(80, "table")]
    [InlineData(60, "text")] // the table has room, but not for the names of the pods, and those are what people copy
    public void The_words_of_the_first_column_are_never_broken(int width, string kind) => Assert.StartsWith(kind, Kind("""
        NAME                    READY   STATUS             RESTARTS      AGE
        web-5d8f7c9b6d-2xkqv    1/1     Running            0             3d4h
        mail-7c6b5d4f9-8hjzp    0/1     CrashLoopBackOff   12 (2m ago)   41m
        """, width));

    [Theory]
    [InlineData(160, "table")]
    [InlineData(100, "table")] // the two long paths go on in the next line
    [InlineData(80, "text")] // here most of the paths would do it
    public void Columns_stay_when_the_table_is_much_higher(int width, string kind) => Assert.StartsWith(kind, Kind($"""
        Filesystem        Size    Used   Avail Capacity iused ifree %iused  Mounted on
        /dev/disk3s1s1   926Gi    13Gi   619Gi     3%    493k  4.3G    0%   /
        /dev/disk3s6     926Gi    20Ki   619Gi     1%       0  6.5G    0%   /System/Volumes/VM
        /dev/disk3s2     926Gi   9.6Gi   619Gi     2%    1.3k  6.5G    0%   /System/Volumes/Preboot
        /dev/disk1s1     550Mi   5.9Mi   526Mi     2%      46  5.4M    0%   /System/Volumes/iSCPreboot
        /dev/disk1s3     550Mi   7.2Mi   526Mi     2%     860  5.4M    0%   /System/Volumes/Hardware
        /dev/disk7s1      18Gi    17Gi   489Mi    98%    696k  5.0M   12%   /private/var/run/{string.Join('/', Enumerable.Repeat("folder", 12))}
        /dev/disk5s1      18Gi    17Gi   491Mi    98%    688k  5.0M   12%   /private/var/run/{string.Join('/', Enumerable.Repeat("folder", 12))}
        """, width));

    [Fact]
    public void A_very_long_cell_is_cut_and_the_numbers_are_not()
    {
        string path = "/usr/lib/" + string.Join('/', Enumerable.Repeat("folder", 80));
        string text = $"USER    PID  %CPU  COMMAND\nann     724  27.2  {path}\nevan  10899   0.1  {path}\n";
        Assert.Equal("""
            USER    PID  %CPU  COMMAND
            ──────────────────────────────────────────────────
            ann     724  27.2  /usr/lib/folder/folder/folder/…
            evan  10899   0.1  /usr/lib/folder/folder/folder/…
            """, KnownText.Find(text, 50)!.ToText(50).TrimEnd());
        Assert.Equal("text", Kind(text, 20));
    }

    [Fact]
    public void A_csv_becomes_a_table_in_every_window() // there are no columns that could stay
    {
        for (int width = 1; width < 100; width++) Assert.NotNull(KnownText.Find("name,town,street\nAnn,London,Baker Street\nEvan,Leeds,Park Lane\n", width));
    }
}
