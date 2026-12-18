namespace Consolette;

// Languages that are made of words, strings and comments like C#. Every one is made when it is used for the first time.
internal sealed partial class Grammar
{
    private const Traits CLike = Traits.Escapes | Traits.Characters | Traits.CapitalTypes;

    public static Grammar Java() => new()
    {
        Keywords = Words("abstract assert break case catch class continue default do else enum exports extends final finally for if implements import " +
            "instanceof interface module native new non-sealed package permits private protected public record requires return sealed static strictfp super switch " +
            "synchronized this throw throws transient try var volatile when while yield"),
        Types = Words("boolean byte char double float int long short void"),
        Literals = Words("true false null"),
        Has = CLike | Traits.TripleQuotes | Traits.Decorators,
    };

    public static Grammar Kotlin() => new()
    {
        Keywords = Words("abstract actual annotation as break by catch class companion const constructor continue crossinline data do else enum expect external " +
            "final finally for fun get if import in infix init inline inner interface internal is lateinit noinline object open operator out override package " +
            "private protected public reified return sealed set super suspend tailrec this throw try typealias val value var vararg when where while"),
        Types = Words("Any Boolean Byte Char Double Float Int Long Nothing Short String Unit"),
        Literals = Words("true false null it"),
        Has = CLike | Traits.TripleQuotes | Traits.Decorators,
    };

    public static Grammar Swift() => new()
    {
        Keywords = Words("actor any as associatedtype async await break case catch class continue convenience default defer deinit didSet do dynamic else enum " +
            "extension fallthrough fileprivate final for func get guard if import in indirect init inout internal is isolated lazy let mutating nonisolated open operator " +
            "optional override private protocol public repeat required rethrows return set some static struct subscript super switch throw throws try typealias unowned " +
            "var weak where while willSet"),
        Types = Words("Any Array Bool Character Dictionary Double Float Int Int32 Int64 Optional Self Set String UInt Void"),
        Literals = Words("true false nil self"),
        Has = Traits.Escapes | Traits.CapitalTypes | Traits.TripleQuotes | Traits.Decorators | Traits.Directives,
    };

    private const string CWords = "auto break case const constexpr continue default do else enum extern for goto if inline register restrict return " +
        "sizeof static static_assert struct switch thread_local typedef typeof union volatile while ";

    private const string CTypes = "bool char double float int int16_t int32_t int64_t int8_t intptr_t long short signed size_t ssize_t uint16_t uint32_t uint64_t uint8_t uintptr_t unsigned void ";

    public static Grammar C() => new()
    {
        Keywords = Words(CWords + "_Alignas _Atomic _Bool _Generic _Noreturn _Static_assert"),
        Types = Words(CTypes + "FILE"),
        Literals = Words("true false NULL nullptr"),
        Has = Traits.Escapes | Traits.Characters | Traits.Directives,
    };

    public static Grammar Cpp() => new()
    {
        Keywords = Words(CWords + "alignas alignof and catch class co_await co_return co_yield concept consteval constinit const_cast decltype delete dynamic_cast " +
            "explicit export final friend import module mutable namespace new noexcept not operator or override private protected public reinterpret_cast requires " +
            "static_cast template this throw try typeid typename using virtual"),
        Types = Words(CTypes + "char16_t char32_t char8_t string string_view wchar_t"),
        Literals = Words("true false nullptr NULL"),
        Has = CLike | Traits.Directives,
    };

    public static Grammar Php() => new()
    {
        Keywords = Words("abstract and as break case catch class clone const continue declare default do echo else elseif empty enddeclare endfor endforeach endif " +
            "endswitch endwhile enum extends final finally fn for foreach function global goto if implements include include_once instanceof insteadof interface isset " +
            "list match namespace new or print private protected public readonly require require_once return static switch throw trait try unset use var while xor yield php", anyCase: true),
        Types = Words("array bool callable float int iterable mixed never object parent self string void"),
        Literals = Words("true false null", anyCase: true),
        OtherComment = "#",
        VariableSign = '$',
        Has = Traits.Escapes | Traits.SingleQuotes | Traits.CapitalTypes,
    };

    public static Grammar Ruby() => new()
    {
        Keywords = Words("alias and attr_accessor attr_reader attr_writer begin break case class def defined? do else elsif end ensure extend for if in include loop " +
            "module next not or private protected public raise redo require require_relative rescue retry return super then undef unless until when while yield"),
        Literals = Words("true false nil self"),
        LineComment = "#",
        BlockStart = "",
        BlockEnd = "",
        VariableSign = '$',
        Has = Traits.Escapes | Traits.SingleQuotes | Traits.Backticks | Traits.Decorators | Traits.CapitalTypes | Traits.Symbols,
    };

    public static Grammar Dart() => new()
    {
        Keywords = Words("abstract as assert async await base break case catch class const continue covariant default deferred do else enum export extends extension " +
            "external factory final finally for get hide if implements import in interface is late library mixin new of on operator part required rethrow return sealed " +
            "set show static super switch sync this throw try type typedef var when while with yield"),
        Types = Words("bool double dynamic int num void String List Map Set Object Future Stream"),
        Literals = Words("true false null"),
        Has = Traits.Escapes | Traits.SingleQuotes | Traits.TripleQuotes | Traits.Decorators | Traits.CapitalTypes,
    };

    public static Grammar Scala() => new()
    {
        Keywords = Words("abstract case catch class def do else enum export extends extension final finally for given if implicit import inline lazy match new object " +
            "opaque override package private protected return sealed super then throw trait try type using val var while with yield"),
        Types = Words("Any AnyRef Boolean Byte Char Double Float Int Long Nothing Short String Unit"),
        Literals = Words("true false null this"),
        Has = CLike | Traits.TripleQuotes | Traits.Decorators,
    };

    public static Grammar Lua() => new()
    {
        Keywords = Words("and break do else elseif end for function goto if in local not or repeat return then until while"),
        Literals = Words("true false nil self"),
        LineComment = "--",
        BlockStart = "--[[",
        BlockEnd = "]]",
        Has = Traits.Escapes | Traits.SingleQuotes,
    };

    public static Grammar FSharp() => new()
    {
        Keywords = Words("abstract and as assert base begin class default delegate do done downcast downto elif else end exception extern finally fixed for fun function " +
            "global if in inherit inline interface internal lazy let match member module mutable namespace new of open or override private public rec return select " +
            "static struct then to try type upcast use val when while with yield"),
        Types = Words("bool byte char decimal double float float32 int int64 list obj option seq string uint32 unit"),
        Literals = Words("true false null None Some Ok Error"),
        BlockStart = "(*",
        BlockEnd = "*)",
        Has = CLike | Traits.TripleQuotes | Traits.CSharpStrings | Traits.Directives,
    };

    public static Grammar VisualBasic() => new()
    {
        Keywords = Words("addhandler addressof alias and andalso as async await byref byval call case catch class const continue declare default delegate dim directcast do " +
            "each else elseif end enum erase error event exit finally for friend from function get gettype global goto handles if implements imports in inherits interface is " +
            "isnot let lib like loop me mod module mustinherit mustoverride mybase namespace narrowing new next not notinheritable notoverridable of on operator option " +
            "optional or orelse overloads overridable overrides paramarray partial private property protected public raiseevent readonly redim removehandler resume return " +
            "select set shadows shared static step stop structure sub synclock then throw to try trycast typeof using when where while widening with withevents writeonly xor yield", anyCase: true),
        Types = Words("boolean byte char date decimal double integer long object sbyte short single string uinteger ulong ushort", anyCase: true),
        Literals = Words("true false nothing", anyCase: true),
        LineComment = "'",
        BlockStart = "",
        BlockEnd = "",
        Has = Traits.DoubledQuotes | Traits.Directives | Traits.CapitalTypes,
    };
}
