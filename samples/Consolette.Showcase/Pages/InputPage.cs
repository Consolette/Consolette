using Consolette.Rendering;
using Consolette.Style;
using Consolette.Input;
using Consolette.Theming;
using Consolette.Text;

namespace Consolette.Showcase;

public sealed class InputPage : ShowcasePage
{
    public override string Name => "input";
    public override string Title => "Input Controls";
    public override string Description => "Text boxes, selectors, and confirmations";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        int y = 1;
        
        WriteHeading(buffer, 2, y, "Text Input");
        y += 2;

        var reader = new TestInputReader();
        reader.SendText("Hello Consolette");

        var textBox = new TextBox(reader)
            .WithLabel("Name")
            .WithPlaceholder("Enter your name...");
        textBox.Focus();
        textBox.Render(buffer, 2, y, 40);
        y += 3;

        var passwordBox = new PasswordBox(reader)
            .WithLabel("Password")
            .WithPlaceholder("Enter password...");
        passwordBox.Render(buffer, 2, y, 40);
        y += 4;

        WriteHeading(buffer, 2, y, "Selection");
        y += 2;

        var select = new Select<string>(reader)
            .WithLabel("Choose a framework")
            .WithMaxVisibleItems(3);
        select.AddItems(new[] { "Apple", "Pear", "Plum", "Cherry", "Fig" });
        select.Render(buffer, 2, y, 40);
        y += 5;

        var multiSelect = new MultiSelect<string>(reader)
            .WithLabel("Select features")
            .WithMaxVisibleItems(4);
        multiSelect.AddItems(new[] { "Tables", "Charts", "Trees", "Input", "Live updates" });
        multiSelect.Render(buffer, 2, y, 40);
        y += 6;

        WriteHeading(buffer, 2, y, "Confirmation");
        y += 2;

        var confirm = new Confirm(reader)
            .WithPrompt("Deploy to production?")
            .WithDefaultToYes(true);
        confirm.Render(buffer, 2, y, 40);
    }

    private static void WriteHeading(ScreenBuffer buffer, int x, int y, string text)
    {
        buffer.WriteText(x, y, text, UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true));
    }
}