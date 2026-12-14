using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Composition;
using System.Numerics;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using Windows.Storage.Pickers;

namespace Mosslight;

internal sealed partial class Shell : Window
{
    static SolidColorBrush Ink(uint rgba) => new(Color.FromArgb((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba));
    bool Dark => root.ActualTheme == ElementTheme.Dark;
    readonly UISettings ui = new();
    readonly AccessibilitySettings accessibility = new();
    bool Motion => !prefs.ReducedMotion && ui.AnimationsEnabled;
    bool Contrast => accessibility.HighContrast;
    SolidColorBrush Edge => Contrast ? new(ui.GetColorValue(UIColorType.Foreground)) : Ink(Dark ? 0x16ffffffu : 0x12000000u);
    SolidColorBrush Surface => Contrast ? new(ui.GetColorValue(UIColorType.Background)) :
        Ink(prefs.Cozy ? (Dark ? 0xff39312f : 0xfffffbf4) : (Dark ? 0xff323232 : 0xe6ffffff));
    SolidColorBrush Accent => Contrast ? new(ui.GetColorValue(UIColorType.Foreground)) :
        Ink(prefs.Cozy ? (Dark ? 0xffffc08b : 0xff9a4817) : (Dark ? 0xff92dfb2 : 0xff14633e));
    static TextBlock Text(string value, double size = 14, int weight = 400, bool subtle = false) => new()
    {
        Text = value,
        FontSize = size,
        FontWeight = new FontWeight { Weight = (ushort)weight },
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
        Opacity = subtle ? .72 : 1,
        IsTextSelectionEnabled = false
    };
    static Image Art(string file, double size = 36) => new()
    {
        Source = new BitmapImage(new Uri("ms-appx:///Assets/" + file + ".png")),
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        VerticalAlignment = VerticalAlignment.Center
    };
    static FontIcon Icon(string glyph, double size = 16) => new() { Glyph = glyph, FontSize = size };
    static StackPanel Stack(double gap, params UIElement[] parts)
    {
        var p = new StackPanel { Spacing = gap, VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in parts) p.Children.Add(part);
        return p;
    }
    static StackPanel Across(double gap, params UIElement[] parts)
    {
        var p = Stack(gap, parts);
        p.Orientation = Orientation.Horizontal;
        return p;
    }
    static Grid Row(UIElement stretch, UIElement? right = null, UIElement? left = null, double gap = 14)
    {
        Grid grid = new() { ColumnSpacing = gap, VerticalAlignment = VerticalAlignment.Center };
        void Part(UIElement item, GridLength size)
        {
            Grid.SetColumn((FrameworkElement)item, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = size });
            grid.Children.Add(item);
        }
        if (left != null) Part(left, GridLength.Auto);
        Part(stretch, new GridLength(1, GridUnitType.Star));
        if (right != null) Part(right, GridLength.Auto);
        return grid;
    }
    Border Card(UIElement content, double padding = 16) => new()
    {
        Background = Surface,
        BorderBrush = Edge,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(padding),
        Child = content
    };
    static StackPanel Label(string heading, string detail)
    {
        var t = Text(heading, 15, 600);
        var sub = Text(detail, 13, 400, true);
        return Stack(3, t, sub);
    }
    static Grid Section(string title, UIElement? right = null)
    {
        var row = Row(Text(title, 19, 600), right);
        row.Margin = new Thickness(0, 8, 0, 0);
        return row;
    }
    static void Hint(FrameworkElement element, string name)
    {
        ToolTipService.SetToolTip(element, name);
        AutomationProperties.SetName(element, name);
    }
    Button ButtonFor(string title, string glyph, Action action, bool primary = false, bool compact = false)
    {
        Button b = new()
        {
            Content = compact ? Icon(glyph) : glyph == "" ? Text(title) : Across(8, Icon(glyph, 15), Text(title)),
            VerticalAlignment = VerticalAlignment.Center,
            MinHeight = 34,
            CornerRadius = new CornerRadius(5)
        };
        if (primary) b.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        if (compact) { b.Width = 36; b.Padding = new Thickness(0); Hint(b, title); }
        b.Click += (_, _) => Guard(action);
        return b;
    }
    Button Small(string title, string glyph, Action action) => ButtonFor(title, glyph, action, false, true);
    static ComboBox Combo(IEnumerable<string> values, string selected, string name)
    {
        ComboBox c = new() { ItemsSource = values.ToArray(), HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 112 };
        c.SelectedItem = selected;
        if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
        AutomationProperties.SetName(c, name);
        return c;
    }
    static ToggleSwitch Switch(bool value, string name, Action<bool> changed)
    {
        var s = new ToggleSwitch { IsOn = value, MinWidth = 0, OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(s, name);
        s.Toggled += (_, _) => changed(s.IsOn);
        return s;
    }
    void Animate(UIElement target, float distance = 10, int delay = 0, bool loop = false)
    {
        if (!Motion) return;
        ElementCompositionPreview.SetIsTranslationEnabled(target, true);
        var v = ElementCompositionPreview.GetElementVisual(target);
        var shift = v.Compositor.CreateVector3KeyFrameAnimation();
        shift.InsertKeyFrame(0, new Vector3(0, distance, 0));
        shift.InsertKeyFrame(1, Vector3.Zero);
        shift.Duration = TimeSpan.FromMilliseconds(loop ? 1800 : 330);
        shift.DelayTime = TimeSpan.FromMilliseconds(delay);
        shift.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        if (loop)
        {
            shift.IterationBehavior = AnimationIterationBehavior.Forever;
            shift.Direction = AnimationDirection.Alternate;
        }
        v.StartAnimation("Translation", shift);
        if (loop) return;
        var fade = v.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0, 0); fade.InsertKeyFrame(1, 1);
        fade.Duration = TimeSpan.FromMilliseconds(210);
        fade.DelayTime = shift.DelayTime;
        fade.DelayBehavior = shift.DelayBehavior;
        v.StartAnimation("Opacity", fade);
    }
    void Lift(FrameworkElement e)
    {
        void To(float y)
        {
            if (!Motion) return;
            ElementCompositionPreview.SetIsTranslationEnabled(e, true);
            var v = ElementCompositionPreview.GetElementVisual(e);
            var a = v.Compositor.CreateVector3KeyFrameAnimation();
            a.InsertKeyFrame(1, new Vector3(0, y, 0));
            a.Duration = TimeSpan.FromMilliseconds(155);
            v.StartAnimation("Translation", a);
        }
        e.PointerEntered += (_, _) => To(-3);
        e.PointerExited += (_, _) => To(0);
        e.PointerCanceled += (_, _) => To(0);
    }
    async Task<bool> Dialog(string title, UIElement content, string ok, string close = "Cancel")
    {
        var d = new ContentDialog
        {
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.RequestedTheme,
            Title = title,
            Content = content,
            PrimaryButtonText = ok,
            CloseButtonText = close,
            DefaultButton = ContentDialogButton.Close
        };
        return await d.ShowAsync() == ContentDialogResult.Primary;
    }
    async Task<string?> Pick(params string[] types)
    {
        var picker = new FileOpenPicker();
        foreach (var type in types) picker.FileTypeFilter.Add(type);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        return (await picker.PickSingleFileAsync())?.Path;
    }
}
