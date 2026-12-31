using System.Collections.Frozen;

namespace Consolette;

/// <summary>
/// Names for small pictures: <c>:rocket:</c> in <c>$"…"</c> and in <see cref="UI.Markup(string)"/> becomes 🚀. An unknown
/// name stays as it is, and so does a time such as 12:30:45. <c>UI.Emoji = false</c> switches them off.
/// </summary>
public static class Emoji
{
    // One group per line, so a name is easy to find.
    private const string Names = """
        smile 😄 grin 😁 joy 😂 laugh 🤣 happy 😊 wink 😉 cool 😎 love 😍 kiss 😘 think 🤔 neutral 😐 sleepy 😴 sad 😢 cry 😭 angry 😠 rage 😡 scream 😱
        sweat 😅 wow 😮 confused 😕 worried 😟 sick 🤒 dizzy 😵 nerd 🤓 party 🥳 star_struck 🤩 shush 🤫 facepalm 🤦 shrug 🤷 clown 🤡 ghost 👻 alien 👽
        robot 🤖 skull 💀 poop 💩 devil 😈 angel 😇 zombie 🧟 ninja 🥷 detective 🕵️ mage 🧙 baby 👶 person 🧑 people 👥 family 👪 eyes 👀 eye 👁️ brain 🧠
        wave 👋 ok_hand 👌 thumbs_up 👍 thumbsup 👍 +1 👍 thumbs_down 👎 thumbsdown 👎 -1 👎 clap 👏 raised_hands 🙌 pray 🙏 handshake 🤝 muscle 💪 fist ✊
        punch 👊 victory ✌️ crossed_fingers 🤞 point_up 👆 point_down 👇 point_left 👈 point_right 👉 hand ✋ writing_hand ✍️ footprints 👣
        heart ❤️ orange_heart 🧡 yellow_heart 💛 green_heart 💚 blue_heart 💙 purple_heart 💜 black_heart 🖤 white_heart 🤍 broken_heart 💔 sparkling_heart 💖
        check ✅ ok ✅ cross ❌ x ❌ warning ⚠️ no_entry ⛔ prohibited 🚫 stop 🛑 question ❓ exclamation ❗ bangbang ‼️ info ℹ️ hundred 💯 100 💯 plus ➕ minus ➖
        times ✖️ divide ➗ infinity ♾️ recycle ♻️ new 🆕 free 🆓 up 🆙 cool_button 🆒 sos 🆘 copyright ©️ registered ®️ tm ™️ radioactive ☢️ biohazard ☣️
        red_circle 🔴 orange_circle 🟠 yellow_circle 🟡 green_circle 🟢 blue_circle 🔵 purple_circle 🟣 brown_circle 🟤 black_circle ⚫ white_circle ⚪
        red_square 🟥 orange_square 🟧 yellow_square 🟨 green_square 🟩 blue_square 🟦 purple_square 🟪 brown_square 🟫 black_square ⬛ white_square ⬜
        arrow_up ⬆️ arrow_down ⬇️ arrow_left ⬅️ arrow_right ➡️ back 🔙 soon 🔜 top 🔝 repeat 🔁 refresh 🔄 shuffle 🔀 play ▶️ pause ⏸️ record ⏺️ fast_forward ⏩ rewind ⏪
        star ⭐ glowing_star 🌟 sparkles ✨ dizzy_star 💫 boom 💥 fire 🔥 zap ⚡ lightning ⚡ sun ☀️ sunny ☀️ cloud ☁️ partly_sunny ⛅ rain 🌧️ storm ⛈️ snow ❄️ snowflake ❄️
        snowman ⛄ rainbow 🌈 umbrella ☔ wind 💨 fog 🌫️ tornado 🌪️ droplet 💧 ocean 🌊 moon 🌙 full_moon 🌕 new_moon 🌑 earth 🌍 globe 🌐 comet ☄️ volcano 🌋 mountain ⛰️
        cat 🐱 dog 🐶 mouse_face 🐭 rabbit 🐰 fox 🦊 bear 🐻 panda 🐼 lion 🦁 tiger 🐯 cow 🐮 pig 🐷 frog 🐸 monkey 🐵 chicken 🐔 penguin 🐧 bird 🐦 owl 🦉 eagle 🦅 duck 🦆
        horse 🐴 unicorn 🦄 bee 🐝 bug 🐛 beetle 🐞 butterfly 🦋 snail 🐌 ant 🐜 spider 🕷️ snake 🐍 turtle 🐢 lizard 🦎 dragon 🐉 dinosaur 🦖 octopus 🐙 crab 🦀 shrimp 🦐
        fish 🐟 whale 🐳 dolphin 🐬 shark 🦈 elephant 🐘 camel 🐫 sheep 🐑 goat 🐐 wolf 🐺 bat 🦇 sloth 🦥 otter 🦦 hedgehog 🦔 gopher 🐹 paw 🐾
        tree 🌳 evergreen 🌲 palm 🌴 cactus 🌵 seedling 🌱 herb 🌿 clover 🍀 maple_leaf 🍁 leaves 🍃 mushroom 🍄 rose 🌹 tulip 🌷 sunflower 🌻 blossom 🌸 bouquet 💐
        apple 🍎 banana 🍌 orange 🍊 lemon 🍋 grapes 🍇 melon 🍈 watermelon 🍉 strawberry 🍓 cherries 🍒 peach 🍑 pineapple 🍍 avocado 🥑 tomato 🍅 carrot 🥕 corn 🌽
        bread 🍞 cheese 🧀 egg 🥚 pizza 🍕 burger 🍔 fries 🍟 hotdog 🌭 taco 🌮 sushi 🍣 ramen 🍜 cookie 🍪 cake 🍰 birthday 🎂 chocolate 🍫 candy 🍬 ice_cream 🍦 popcorn 🍿 salt 🧂
        coffee ☕ tea 🍵 beer 🍺 beers 🍻 wine 🍷 cocktail 🍸 champagne 🍾 milk 🥛 water 🥤
        rocket 🚀 ship 🚢 sailboat ⛵ anchor ⚓ airplane ✈️ helicopter 🚁 car 🚗 taxi 🚕 bus 🚌 truck 🚚 tractor 🚜 train 🚆 metro 🚇 bike 🚲 scooter 🛵 ambulance 🚑 fire_engine 🚒
        police_car 🚓 traffic_light 🚦 construction 🚧 fuel ⛽ satellite 🛰️ ufo 🛸 house 🏠 home 🏠 office 🏢 factory 🏭 school 🏫 hospital 🏥 bank 🏦 hotel 🏨 castle 🏰 tent ⛺ stadium 🏟️
        beach 🏖️ island 🏝️ desert 🏜️ map 🗺️ compass 🧭 pin 📌 pushpin 📌 round_pin 📍
        computer 💻 laptop 💻 desktop 🖥️ keyboard ⌨️ mouse 🖱️ printer 🖨️ phone 📱 telephone ☎️ battery 🔋 plug 🔌 disk 💾 floppy_disk 💾 cd 💿 dvd 📀 camera 📷 video 🎥 tv 📺 radio 📻
        antenna 📡 signal 📶 bulb 💡 flashlight 🔦 candle 🕯️ wrench 🔧 hammer 🔨 tools 🛠️ hammer_and_wrench 🛠️ screwdriver 🪛 saw 🪚 gear ⚙️ nut 🔩 brick 🧱 chain ⛓️ link 🔗 magnet 🧲
        ladder 🪜 toolbox 🧰 microscope 🔬 telescope 🔭 test_tube 🧪 dna 🧬 pill 💊 syringe 💉 thermometer 🌡️ bandage 🩹 stethoscope 🩺
        lock 🔒 unlock 🔓 key 🔑 old_key 🗝️ shield 🛡️ bomb 💣 crystal_ball 🔮 bell 🔔 no_bell 🔕 speaker 🔊 mute 🔇 megaphone 📣 loudspeaker 📢 mail 📧 email 📧 envelope ✉️ inbox 📥 outbox 📤
        package 📦 mailbox 📫 speech 💬 speech_balloon 💬 thought 💭 clipboard 📋 memo 📝 note 📝 pencil ✏️ pen 🖊️ paintbrush 🖌️ crayon 🖍️ art 🎨 palette 🎨 scissors ✂️ paperclip 📎 ruler 📏
        book 📖 books 📚 notebook 📓 newspaper 📰 bookmark 🔖 label 🏷️ page 📄 file 📄 scroll 📜 folder 📁 open_folder 📂 file_folder 📁 card_box 🗃️ cabinet 🗄️ trash 🗑️ wastebasket 🗑️
        calendar 📅 chart 📊 bar_chart 📊 chart_up 📈 chart_down 📉 search 🔍 magnifier 🔍 mag 🔍 money 💰 moneybag 💰 dollar 💵 euro 💶 coin 🪙 credit_card 💳 receipt 🧾 gem 💎 scales ⚖️ briefcase 💼
        clock 🕒 alarm ⏰ stopwatch ⏱️ timer ⏲️ watch ⌚ hourglass ⌛ hourglass_flowing ⏳
        trophy 🏆 medal 🏅 gold 🥇 silver 🥈 bronze 🥉 crown 👑 gift 🎁 balloon 🎈 tada 🎉 confetti 🎊 ribbon 🎀 ticket 🎫 target 🎯 dart 🎯 dice 🎲 game 🎮 joystick 🕹️ puzzle 🧩 chess ♟️
        soccer ⚽ basketball 🏀 football 🏈 tennis 🎾 volleyball 🏐 baseball ⚾ golf ⛳ ski 🎿 run 🏃 swim 🏊 music 🎵 notes 🎶 guitar 🎸 piano 🎹 drum 🥁 trumpet 🎺 violin 🎻 microphone 🎤
        headphones 🎧 movie 🎬 clapper 🎬 glasses 👓 sunglasses 🕶️ shirt 👕 shoe 👟 hat 🎩 backpack 🎒 broom 🧹 basket 🧺 cart 🛒 door 🚪 bed 🛏️ chair 🪑 shower 🚿 toilet 🚽 soap 🧼 sponge 🧽
        flag 🚩 checkered_flag 🏁 white_flag 🏳️ black_flag 🏴 pirate 🏴‍☠️ rainbow_flag 🏳️‍🌈
        """;

    private static readonly FrozenDictionary<string, string> ByName = Read().ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly int Longest = ByName.Keys.Max(name => name.Length);

    /// <summary>All names and their pictures.</summary>
    public static IReadOnlyDictionary<string, string> All => ByName;

    /// <summary>The picture of a name such as "rocket", or null.</summary>
    public static string? Find(string name) => ByName.GetValueOrDefault((name ?? string.Empty).Trim(':'));

    /// <summary>Replaces the names in a plain text: "ready :rocket:" becomes "ready 🚀".</summary>
    public static string Replace(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Contains(':')) return text;
        var all = new System.Text.StringBuilder(text.Length);
        int last = 0; // behind the last picture
        for (int i = 0; i < text.Length;)
        {
            if (At(text, i, text.Length, last) is { } found)
            {
                all.Append(found.Picture);
                last = i += found.Length;
            }
            else all.Append(text[i++]);
        }

        return all.ToString();
    }

    /// <summary>
    /// The picture whose name begins at this ":" and ends before <paramref name="stop"/>, and how long it is with both ":".
    /// <paramref name="after"/> is the place behind the last picture, so that two names can stand together.
    /// </summary>
    internal static (string Picture, int Length)? At(string text, int start, int stop, int after = -1)
    {
        // "a:b:c", "12:30:45" and "fe80::100:1" are no pictures: before the first ":" stands no letter, no number and no
        // other ":", except the end of another name.
        if (text[start] != ':' || (start > 0 && start != after && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == ':'))) return null;
        int last = Math.Min(stop, start + Longest + 2);
        for (int i = start + 1; i < last; i++)
        {
            char c = text[i];
            if (c == ':' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1])) return null;
            if (c == ':') return i > start + 1 && ByName.TryGetValue(text[(start + 1)..i], out string? picture) ? (picture, i - start + 1) : null;
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '+')) return null;
        }

        return null;
    }

    private static Dictionary<string, string> Read()
    {
        string[] words = Names.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i + 1 < words.Length; i += 2) names[words[i]] = words[i + 1];
        return names;
    }
}

public static partial class UI
{
    /// <summary>False: names such as <c>:rocket:</c> in <c>$"…"</c> and <see cref="Markup(string)"/> stay text.</summary>
    public static bool Emoji
    {
        get => Visitor.Now?.Emoji ?? _emoji;
        set
        {
            if (Visitor.Now is { } person) person.Emoji = value;
            else _emoji = value;
        }
    }

    private static bool _emoji = true;
}
