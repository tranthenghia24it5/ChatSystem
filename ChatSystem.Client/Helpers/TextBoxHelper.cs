using System.Windows;

namespace ChatSystem.Client.Helpers;

/// <summary>Attached property cho PillTextBox: Hint (chu mo) va Icon (ky tu Segoe MDL2).</summary>
public static class TextBoxHelper
{
    public static readonly DependencyProperty HintProperty =
        DependencyProperty.RegisterAttached("Hint", typeof(string), typeof(TextBoxHelper), new PropertyMetadata(""));

    public static string GetHint(DependencyObject obj) => (string)obj.GetValue(HintProperty);
    public static void SetHint(DependencyObject obj, string value) => obj.SetValue(HintProperty, value);

    public static readonly DependencyProperty IconProperty =
        DependencyProperty.RegisterAttached("Icon", typeof(string), typeof(TextBoxHelper), new PropertyMetadata(""));

    public static string GetIcon(DependencyObject obj) => (string)obj.GetValue(IconProperty);
    public static void SetIcon(DependencyObject obj, string value) => obj.SetValue(IconProperty, value);
}