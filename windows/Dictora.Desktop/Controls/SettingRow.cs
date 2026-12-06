using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Dictora.Desktop.Controls;

/// <summary>Label and description on the left, a control on the right. The control inherits the label as its accessible name.</summary>
public sealed class SettingRow : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<SettingRow, string?>(nameof(Title));
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<SettingRow, string?>(nameof(Description));

    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

    /// <summary>The control this row named, so a later title change can follow and a text button can be given back its own name.</summary>
    Control? _named;
    Control? _described;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty || change.Property == TitleProperty || change.Property == DescriptionProperty) NameContent();
    }

    void NameContent()
    {
        if (Content is not Control c) return;
        if (!ReferenceEquals(c, _named)) _named = null;
        // A control that shows its own text ("Reset position") keeps it, so what Narrator says matches what is on screen.
        if (c is ContentControl { Content: string text } && !string.IsNullOrWhiteSpace(text))
        {
            if (_named is not null) c.ClearValue(AutomationProperties.NameProperty);
            _named = null;
        }
        else if (_named is not null || string.IsNullOrEmpty(AutomationProperties.GetName(c)))
        {
            AutomationProperties.SetName(c, Title ?? "");
            _named = c;
        }
        // The description is read after the name, as the control's help text.
        if (!ReferenceEquals(c, _described)) _described = null;
        if (_described is not null || string.IsNullOrEmpty(AutomationProperties.GetHelpText(c)))
        {
            AutomationProperties.SetHelpText(c, Description ?? "");
            _described = c;
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        NameContent();
    }
}
